"""Bake the four supplied GLB characters into Unity's compact SkyTrio rig format.

Run with Python 3, NumPy and Pillow. Input filenames appear in FILES below.
The output stores parent-local transforms with unit scale. Rest rotations are
identity so animator code can adjust any joint about the same axes. Mesh data
is in model space with +Y up, +Z forward and UVs measured from the bottom left.
"""
import io
import json
from pathlib import Path
import struct
import sys

import numpy as np
from PIL import Image

FILES = {
    "Dragonite": "dragonite_official.glb",
    "Rayquaza": "rayquaza.glb",
    "Mega": "rayquaza_mega.glb",
    "Arceus": "pokemon_x_y_-_493_arceus.glb",
}


def rotation(q):
    x, y, z, w = np.array(q) / np.linalg.norm(q)
    return np.array([[1-2*y*y-2*z*z, 2*x*y-2*z*w, 2*x*z+2*y*w],
                     [2*x*y+2*w*z, 1-2*x*x-2*z*z, 2*y*z-2*w*x],
                     [2*x*z-2*y*w, 2*y*z+2*w*x, 1-2*x*x-2*y*y]])


def matrix(n):
    if "matrix" in n:
        return np.array(n["matrix"]).reshape((4, 4)).T
    m = np.eye(4)
    m[:3, :3] = rotation(n.get("rotation", (0, 0, 0, 1))) * n.get("scale", (1, 1, 1))
    m[:3, 3] = n.get("translation", (0, 0, 0))
    return m


class Model:
    def __init__(self, file, static=False):
        with file.open("rb") as f:
            magic, version, size, n, chunk = struct.unpack("<4sIII4s", f.read(20))
            if magic != b"glTF" or version != 2 or file.stat().st_size != size or chunk != b"JSON":
                raise ValueError("Not a glTF 2 binary: " + str(file))
            self.d = json.loads(f.read(n))
            length, chunk = struct.unpack("<I4s", f.read(8))
            self.data = f.read(length)
            if chunk != b"BIN\0" or len(self.data) != length:
                raise ValueError("Expected one embedded glTF binary buffer")
        self.nodes = self.d["nodes"]
        self.parent = {c: i for i, n in enumerate(self.nodes) for c in n.get("children", [])}
        self.local = np.array([matrix(n) for n in self.nodes])
        self.faces = [p for n in self.nodes if "mesh" in n for p in self.d["meshes"][n["mesh"]]["primitives"]]
        if static:
            return
        if len(self.d.get("skins", [])) != 1:
            raise ValueError(f"{file.name} must contain one character rig")
        self.joints = self.d["skins"][0]["joints"]
        self.names = [self.nodes[i]["name"] for i in self.joints]
        self.inverse = self.read(self.d["skins"][0]["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float)
        self.bind = self.globals(self.local)[self.joints]
        for primitive in self.faces:
            if primitive.get("mode", 4) != 4 or "indices" not in primitive:
                raise ValueError("Expected indexed triangles")
            if "JOINTS_1" in primitive["attributes"]:
                raise ValueError("SKY1 supports at most four bone influences per vertex")

    def globals(self, local):
        out = local.copy()
        for child, p in sorted(self.parent.items()):
            if child <= p:
                raise ValueError("Expected nodes in hierarchy order")
            out[child] = out[p] @ out[child]
        return out

    def read(self, index):
        a = self.d["accessors"][index]
        view = self.d["bufferViews"][a["bufferView"]]
        offset = a.get("byteOffset", 0) + view.get("byteOffset", 0)
        dtype = np.dtype({5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[a["componentType"]])
        width = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]
        stride = view.get("byteStride", width*dtype.itemsize)
        data = np.ndarray((a["count"], width), dtype, self.data, offset, (stride, dtype.itemsize))
        return data / np.iinfo(dtype).max if a.get("normalized", False) else data

    def picture(self, index):
        source = self.d["textures"][index]["source"]
        v = self.d["bufferViews"][self.d["images"][source]["bufferView"]]
        start = v.get("byteOffset", 0)
        return Image.open(io.BytesIO(self.data[start:start + v["byteLength"]])).convert("RGBA")

    def attr(self, key):
        return np.vstack([self.read(p["attributes"][key]) for p in self.faces])


def ribbon(a, side, head, head_frame):
    # Parameterize the streamers by distance along their respective centerlines.
    # Rotating the whole cross section keeps the tips attached around tight bends.
    length = 27.33 if a else 14.39
    base = np.array([side*1.90, -.18, 12.29]) if a else np.array([side*1.63, 2.15, 10.22])
    t = np.linspace(0, 1, 1001)
    keys = [0, .1, .25, .4, .55, .7, .85, 1]
    yaw = [0, 34, 46, 71, 142, 184, 199, 204] if a else [0, 22, 42, 70, 122, 168, 182, 198]
    pitch = [0, 12, -10, -42, -66, -44, 2, 23] if a else [0, 25, 18, 4, -16, -41, -55, -68]
    yaw = side * np.radians(np.interp(t, keys, yaw))
    pitch = np.radians(np.interp(t, keys, pitch))
    cy, sy, cp, sp = np.cos(yaw), np.sin(yaw), np.cos(pitch), np.sin(pitch)
    axes = np.array([[cy, -sy*sp, -sy*cp], [t*0, cp, -sp], [sy, cy*sp, cy*cp]]).transpose(2, 0, 1)
    axes = head_frame @ axes
    center = np.vstack([np.zeros(3), -np.cumsum((axes[1:,:,2]+axes[:-1,:,2])*(.0005*length), axis=0)])
    center += head_frame @ (base-[0, 0, head])
    return axes, center, base - np.outer(t,[0,0,length])


def coil(model, mega):
    """Curve the rest skeleton by arc length. Keep the head and claws rigid."""
    if mega:
        # The source skin collapses the final 22 right-side joints onto two
        # ancestors. Restore their mirrored pivots without moving any vertices.
        joints = {n.split("_")[0]:i for i,n in enumerate(model.names)}
        for name, i in joints.items():
            if not name.startswith("R"):
                continue
            new = model.bind[joints["L" + name[1:]],:3,3] * [-1,1,1]
            if np.linalg.norm(model.bind[i,:3,3] - new) > .01:
                transform = model.bind[i] @ model.inverse[i]
                model.bind[i,:3,3] = new
                model.inverse[i] = np.linalg.solve(model.bind[i], transform)
    head, length = (12.38, 26.5) if mega else (16.59, 24.8)
    t = np.arange(1501) * .001
    keys = [0, .06, .15, .24, .35, .46, .57, .68, .8, .94, 1.15, 1.5]
    pitch = np.radians(np.interp(t, keys, [-5 if mega else 10, 17, 62, 105, 138, 128, 90, 35, -8, -63, -90, -118]))
    roll = np.radians(np.interp(t, keys, [0, 0, 8, 38, 65, -10, -58, -78, -66, -38, 33, 190]))
    cp, sp, cr, sr = np.cos(pitch), np.sin(pitch), np.cos(roll), np.sin(roll)
    # Local +Z runs from the tail toward the nose.
    axes = np.array([[cr, -sr*cp, -sr*sp], [sr, cr*cp, cr*sp], [t*0, -sp, cp]]).transpose(2, 0, 1)
    center = np.vstack([np.zeros(3), -np.cumsum((axes[1:,:,2] + axes[:-1,:,2]) * (.0005 * length), axis=0)])
    paths = {(a, side): ribbon(a, side, head, axes[0]) for a in (True, False) for side in (1, -1)} if mega else {}
    rest = model.bind.copy()
    for i, name in enumerate(model.names):
        x, _, z = model.bind[i,:3,3]
        if name.startswith(("Head", "Jaw", "EndHead", "EndJaw")):
            z = head
        if "FeelerA" in name or "FeelerB" in name:
            frames, path, origins = paths["FeelerA" in name, np.sign(x)]
            index = np.abs(origins[:,2]-z).argmin()
            rot, target, anchor = frames[index], path[index], origins[index]
        else:
            index = int(np.clip(round(1000*(head-z)/length), 0, len(t)-1))
            rot = axes[index]
            target = center[index]
            anchor = np.array([0, 0, head - length*t[index]])
        rest[i,:3,:3] = rot @ model.bind[i,:3,:3]
        rest[i,:3,3] = rot @ (model.bind[i,:3,3] - anchor) + target
    # Fold the outstretched claws into a guarded pose with elbows below the jaw.
    for side,sign in (("L",1),("R",-1)):
        for name, axis, angle in (("Arm",2,-16),("ForeArm",1,-43)):
            bone = next(i for i,n in enumerate(model.names) if n.startswith(side+name+"_"))
            descendants = {model.joints[bone]}
            q = np.zeros(4)
            q[axis] = np.sin(np.radians(angle*sign*.5))
            q[3] = np.cos(np.radians(angle*.5))
            rot = rotation(q)
            pivot = rest[bone,:3,3].copy()
            for i,joint in enumerate(model.joints):
                if joint in descendants or model.parent[joint] in descendants:
                    descendants.add(joint)
                    rest[i,:3,:3] = rot @ rest[i,:3,:3]
                    rest[i,:3,3] = pivot + rot @ (rest[i,:3,3] - pivot)
    return rest


def sample(model, code):
    """Sample the original skeletal motion uniformly including both endpoints."""
    anim = next(a for a in model.d["animations"] if a["name"].split("_")[3] == code)
    tracks = []
    for c in anim["channels"]:
        source = anim["samplers"][c["sampler"]]
        if source.get("interpolation", "LINEAR") != "LINEAR":
            raise ValueError("Expected LINEAR animation")
        times = model.read(source["input"]).ravel().astype(float)
        values = model.read(source["output"]).astype(float)
        tracks.append((c["target"]["node"], c["target"]["path"], times, values))
    start = min(t[2][0] for t in tracks)
    end = max(t[2][-1] for t in tracks)
    frames = np.linspace(start, end, round(30*(end-start))+1)
    local = np.repeat(model.local[:,None,:,:], len(frames), axis=1)
    scales = np.linalg.norm(local[:,:,:3,:3], axis=2)
    local[:,:,:3,:3] /= scales[:,:,None,:]
    for node,path,times,values in tracks:
        # Keep quaternion interpolation on the shortest arc. Input poses in
        # these files are already sampled at 60 Hz before optimization.
        if path == "rotation":
            values = continuous(values)
        samples = np.stack([np.interp(frames, times, v) for v in values.T], axis=1)
        if path == "translation":
            local[node,:,:3,3] = samples
        elif path == "rotation":
            local[node,:,:3,:3] = [rotation(q) for q in samples]
        elif path == "scale":
            scales[node] = samples
    local[:,:,:3,:3] *= scales[:,:,None,:]
    if code in ("00030", "00100", "20100"):
        # Strip only the motion of the locomotion root. Its sibling LOD nodes
        # are stationary and the character motor owns all stage displacement.
        origin = model.joints[model.names.index("origin_67")]
        local[origin,:,:3,3] = 0
    return end-start, model.globals(local)[model.joints].swapaxes(0,1)


def continuous(q):
    sign = np.where((q[:-1]*q[1:]).sum(axis=-1, keepdims=True) < 0, -1., 1.)
    q = q.copy()
    q[1:] *= sign.cumprod(axis=0)
    return q


def unit_quat(r):
    # Recover q from the longest column of the 4x4 outer product 4 q q^T.
    q = np.empty((*r.shape[:-2], 4, 4))
    trace = np.trace(r, axis1=-2, axis2=-1)
    q[...,:3,:3] = r+r.swapaxes(-1,-2) + (1-trace)[...,None,None]*np.eye(3)
    q[...,3,3] = 1+trace
    q[...,3,:3] = q[...,:3,3] = np.stack([r[...,2,1]-r[...,1,2],r[...,0,2]-r[...,2,0],
                                         r[...,1,0]-r[...,0,1]],axis=-1)
    largest = q.diagonal(axis1=-2, axis2=-1).argmax(axis=-1)
    column = np.take_along_axis(q,largest[...,None,None],axis=-1)[...,0]
    return continuous(column / np.linalg.norm(column,axis=-1,keepdims=True))


def relative_pose(frames, rest, parents, mirror, pivot, scale):
    """Convert glTF world transforms to parent-local animation on the posed rig."""
    pos = (frames[:,:,:3,3]-pivot)*mirror*scale
    rot = frames[:,:,:3,:3] @ np.linalg.inv(rest[:,:3,:3])
    rot *= np.outer(mirror,mirror)
    rot /= np.linalg.norm(rot,axis=-2,keepdims=True)
    inverse_parent = rot[:,parents[1:]].swapaxes(-1,-2)
    pos[:,1:] = (inverse_parent @ (pos[:,1:] - pos[:,parents[1:]])[...,None])[...,0]
    rot[:,1:] = inverse_parent @ rot[:,1:]
    return np.concatenate([pos,unit_quat(rot)],axis=-1).astype("<f4")


def write_name(f, s):
    b = s.encode("utf-8")
    f.write(struct.pack("<H", len(b)) + b)


def write_meshes(f, model, vertices, normals, joints, weights):
    uv = model.attr("TEXCOORD_0")
    uv[:,1] = 1-uv[:,1]
    if not all(np.isfinite(arr).all() for arr in (vertices, normals, uv)):
        raise ValueError("Non-finite vertex data")
    dtype = [("pos","<f4",3), ("normal","<f4",3), ("uv","<f4",2), ("bones","<i4",4), ("weights","<f4",4)]
    packed = np.empty(len(uv), dtype=dtype)
    for (name, _, _), data in zip(dtype, [vertices, normals, uv, joints, weights]):
        packed[name] = data
    groups = {}
    start = 0
    for p in model.faces:
        size = len(model.read(p["attributes"]["POSITION"]))
        color = model.d["materials"][p["material"]]["pbrMetallicRoughness"]
        if not np.allclose(color.get("baseColorFactor", [1,1,1,1]), 1):
            raise ValueError("Expected the diffuse colors to be baked into the textures")
        tex = color["baseColorTexture"]["index"]
        group = groups.setdefault(tex, [[], [], 0])
        group[0].append(packed[start:start+size])
        # Mirroring glTF X changes the winding.
        triangles = model.read(p["indices"]).astype(int).reshape(-1,3)[:,[0,2,1]]
        if triangles.max() >= size:
            raise ValueError("Triangle refers to a missing vertex")
        group[1].append(triangles + group[2])
        group[2] += size
        start += size
    f.write(struct.pack("<i", len(groups)))
    for tex, (pieces, indices, count) in groups.items():
        if not 0 < count < 65535:
            raise ValueError("Expected a mesh with 16-bit vertex indices")
        png = io.BytesIO()
        model.picture(tex).save(png, "PNG")
        f.write(struct.pack("<i", png.tell()) + png.getvalue())
        f.write(struct.pack("<i", count))
        f.write(np.concatenate(pieces).tobytes())
        index = np.vstack(indices).astype("<i4")
        f.write(struct.pack("<i", index.size))
        f.write(index.tobytes())


def bake(kind, model, dest):
    parents = np.array([model.joints.index(model.parent[j]) if i else -1 for i,j in enumerate(model.joints)])
    if np.any(parents >= np.arange(len(parents))):
        raise ValueError("Expected parent-first skin joints")
    joints = model.attr("JOINTS_0")
    weights = model.attr("WEIGHTS_0")
    if joints.max() >= len(parents) or not np.isfinite(weights).all() or weights.min() < 0:
        raise ValueError("Invalid bone index or weight")
    if np.any(weights.sum(axis=1) == 0):
        raise ValueError("The source contains unweighted vertices")
    if np.any(np.diff(weights, axis=1) > 0):
        # Unity's BoneWeight expects the strongest influence first.
        order = np.argsort(-weights, axis=1)
        weights = np.take_along_axis(weights, order, axis=1)
        joints = np.take_along_axis(joints, order, axis=1)
    weights /= weights.sum(axis=1, keepdims=True)
    rest = model.bind
    clips = {}
    serpent = kind in ("Rayquaza", "Mega")
    if serpent:
        rest = coil(model, kind == "Mega")
    if kind == "Dragonite":
        ids = {"Idle":"00000", "Walk":"00030", "Run":"00100", "Air":"20100",
               "Claw":"20400", "Punch":"20410", "Meteor":"20450", "Roar":"20300"}
        clips = {name: sample(model, code) for name, code in ids.items()}
        beam = [sample(model, c) for c in ("20460", "20461", "20462")]
        clips["Beam"] = sum(d for d,f in beam), np.concatenate([f if i == 0 else f[1:] for i,(_,f) in enumerate(beam)])
        rest = clips["Idle"][1][0]
    skin = ((rest @ model.inverse)[joints] * weights[:,:,None,None]).sum(axis=1)
    xyz = (skin[:,:3,:3] @ model.attr("POSITION")[:,:,None])[:,:,0] + skin[:,:3,3]
    normals = (skin[:,:3,:3] @ model.attr("NORMAL")[:,:,None])[:,:,0]
    mirror = np.array([-1,1,1])
    normals = normals * mirror / np.linalg.norm(normals, axis=1, keepdims=True)
    bottom = xyz[:,1].min()
    height = np.ptp(xyz[:,1])
    size = {"Dragonite":2.1, "Arceus":2.5, "Mega":3.25, "Rayquaza":2.8}[kind]
    scale = size / height
    pivot = np.array([0,bottom, -2.2 if serpent else 0])
    xyz = (xyz - pivot) * mirror * scale
    pos = (rest[:,:3,3] - pivot) * mirror * scale
    local = pos.copy()
    local[1:] -= pos[parents[1:]]
    with dest.open("wb") as f:
        f.write(struct.pack("<4si", b"SKY1", len(parents)))
        for i,name in enumerate(model.names):
            write_name(f, name)
            f.write(struct.pack("<i7f", parents[i], *local[i], 0,0,0,1))
        write_meshes(f,model,xyz,normals,joints,weights)
        f.write(struct.pack("<i",len(clips)))
        for name, (seconds, frames) in clips.items():
            write_name(f, name)
            f.write(struct.pack("<fi", seconds, len(frames)))
            pose = relative_pose(frames,rest,parents,mirror,pivot,scale)
            if not np.isfinite(pose).all():
                raise ValueError("Invalid animation transform in " + name)
            f.write(pose.tobytes())
    print(kind, len(xyz), "vertices, bounds", xyz.min(axis=0).round(2), xyz.max(axis=0).round(2))
    for name,p in zip(model.names,pos):
        if name.lower().startswith(("head", "jaw", "waist", "tail15", "tail11")):
            print(name,p.round(2))


def main(src, dest):
    dest.mkdir(parents=True, exist_ok=True)
    for kind, filename in FILES.items():
        bake(kind, Model(src / filename), dest / (kind + ".bin"))


if __name__ == "__main__":
    if len(sys.argv) != 3:
        raise SystemExit("Usage: python bake.py <input_glb_directory> <output_directory>")
    main(Path(sys.argv[1]), Path(sys.argv[2]))


"""Validate the release archive, baked rigs and local game assets using the standard library."""
import base64
import io
import json
import math
from pathlib import Path
import re
import struct
import sys
import wave
from array import array
import zipfile
import zlib


ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "Art"
HEADS = {"Dragonite": "head_17", "Rayquaza": "Head_037", "Mega": "Head_053", "Arceus": "Head_044", "Haxorus": "Head", "Greninja": "head_8", "Ash": "head_8"}
ICONS = "Claw Punch Agility Beam Meteor Flight Ascent Mega Judgement Swift Multitype Dash Tail Pulse Dance Outrage WaterShuriken SuperWaterShuriken Cut AerialAce Bond DoubleTeam".split()
STATES = ("DragonClaw ThunderPunch Agility HyperBeam DracoMeteor FlightMain PrimaryMeteor "
          "SecondaryBeam DragonAscent MegaEvolution JudgementDay Swift ArceusDash DragonTail DragonPulse DragonDance Outrage WaterShuriken SuperWaterShuriken Cut AerialAce BattleBond DoubleTeam NinjaMain DecoyShuriken").split()


def check_png(data, size=None):
    assert data[:16] == b"\x89PNG\r\n\x1a\n\0\0\0\rIHDR"
    width, height = struct.unpack_from(">II", data, 16)
    assert width and height and (size is None or width == height == size), (width, height)
    offset, pixels = 8, False
    while offset < len(data):
        length, tag = struct.unpack_from(">I4s", data, offset)
        end = offset + 8 + length
        assert zlib.crc32(data[offset+4:end]) == struct.unpack_from(">I", data, end)[0], tag
        pixels |= tag == b"IDAT" and length > 0
        offset = end + 4
    assert pixels and tag == b"IEND" and offset == len(data)


def check_pose(values):
    assert all(map(math.isfinite, values))
    assert abs(sum(q*q for q in values[3:]) - 1) < 0.001, "Bad rotation"


def check_model(species, data):
    """Read the same SKY1 data layout as the runtime, including every skin weight and pose."""
    f = io.BytesIO(data)

    def read(n):
        assert n >= 0
        chunk = f.read(n)
        assert len(chunk) == n, f"Truncated {species} model at byte {f.tell()}"
        return chunk

    def count():
        return struct.unpack("<i", read(4))[0]

    def label():
        return read(struct.unpack("<H", read(2))[0]).decode("utf8")

    assert read(4) == b"SKY1", species
    bones = count()
    names = set()
    for i in range(bones):
        name, parent = label(), count()
        assert name and name not in names, (species, name)
        assert parent == -1 if i == 0 else 0 <= parent < i, (species, name, parent)
        names.add(name)
        check_pose(struct.unpack("<7f", read(28)))
    assert HEADS[species] in names, f"Wrong skeleton for {species}"

    groups = count()
    assert groups > 0
    vertices = triangles = 0
    for surface in range(groups):
        check_png(read(count()))
        n = count()
        assert n >= 3
        for v in struct.iter_unpack("<8f4i4f", read(64*n)):
            assert all(map(math.isfinite, v))
            assert min(v[8:12]) >= 0 and max(v[8:12]) < bones
            assert min(v[12:]) >= 0 and abs(sum(v[12:]) - 1) < 0.001
            if species == "Ash" and surface == 2:
                # The forming back piece is anchored to this spine joint
                # until the active Ash skin takes over its vertex weights.
                assert sum(w for joint,w in zip(v[8:12],v[12:]) if joint == 5) > .85
        indices = count()
        assert indices > 0 and indices % 3 == 0
        assert all(0 <= index < n for index, in struct.iter_unpack("<i", read(4*indices)))
        vertices += n
        triangles += indices // 3

    clips = set()
    number = count()
    assert number >= 0
    for _ in range(number):
        name = label()
        assert name and name not in clips
        clips.add(name)
        seconds, frames = struct.unpack("<fi", read(8))
        assert math.isfinite(seconds) and seconds > 0 and frames >= 2
        for pose in struct.iter_unpack("<7f", read(frames*bones*28)):
            check_pose(pose)
    if species in ("Greninja", "Ash"):
        assert groups == 4
        assert "right_hand_36" in names and bones == 73
        assert set("Idle Rise Fall Cut AerialAce WaterShuriken SuperWaterShuriken Bond DoubleTeam Tuck".split()) <= clips
        assert set(("Run RunFFR RunFR RunFRR StrafeR RunBRR RunBR RunBBR "
                    "Back RunBBL RunBL RunBLL StrafeL RunFLL RunFL RunFFL").split()) <= clips
    if species == "Dragonite":
        assert set("Idle Walk Run Air Claw Punch Beam Meteor Roar".split()) <= clips
    assert f.tell() == len(data), f"Trailing {species} mesh data"
    print(f"{species}: {vertices} vertices, {triangles} triangles, {bones} bones, {number} baked clips.")


def check_archive(archive):
    plugin = "plugins/BoycesMod/BoycesMod.dll"
    documents = ["manifest.json", "README.md", "CREDITS.md"]
    with zipfile.ZipFile(archive) as z:
        assert sorted(z.namelist()) == sorted([plugin, "icon.png", *documents])
        for name in documents:
            assert z.read(name).strip() and z.read(name) == (ROOT / name).read_bytes(), name
        manifest = json.loads(z.read("manifest.json"))
        version = manifest["version_number"]
        assert manifest["name"] == "BoycesMod" and archive.name == f"BoycesMod-{version}.zip"
        assert manifest["dependencies"] == ["bbepis-BepInExPack-5.4.2122"]
        assert z.read("icon.png") == (ART / "icon.png").read_bytes()
        check_png(z.read("icon.png"), 256)
        dll = z.read(plugin)
    assert dll[:2] == b"MZ" and dll == (archive.parent / "BoycesMod.dll").read_bytes()
    for token in ["uk.boyce.ror2.skytrio", "Boyce's Mod", "BepInPlugin", "BaseUnityPlugin", version]:
        assert token.encode() in dll, token
    for state in STATES:
        assert state.encode() + b"\0" in dll, state

    def resource(path, name):
        data = path.read_bytes()
        assert name.encode() + b"\0" in dll and data in dll, name
        return data

    for key in ICONS:
        check_png(resource(ART / "Icons" / (key + ".png"), key + ".png"), 128)
    for species in HEADS:
        check_png(resource(ART / (species + ".png"), species + "Portrait.png"), 256)
        check_model(species, resource(ROOT / "Models" / (species + ".bin"), species + ".bin"))
    for key, seconds in {"Ascent": 4.25, "Blast": 1.4, "Meteor": 1.4, "Evolution": 4.5}.items():
        name = key + ".wav"
        data = resource(ROOT / "Audio" / name, name)
        with wave.open(io.BytesIO(data)) as clip:
            assert clip.getparams()[:4] == (2, 2, 48000, int(48000*seconds)), name
            pcm = clip.readframes(clip.getnframes())
            assert data[36:40] == b"data" and data[44:] == pcm, name
            samples = array("h", pcm)
            if sys.byteorder == "big":
                samples.byteswap()
            for channel in (samples[::2], samples[1::2]):
                assert 8000 < max(map(abs, channel)) < 32767 and abs(channel[-1]) < 3, name
    print(f"Verified archive, DLL, {len(STATES)} states, {len(ICONS)} icons, {len(HEADS)} portraits, {len(HEADS)} rigs and four stereo effects.")


def check_game(data):
    sources = "\n".join(f.read_text(encoding="utf8") for f in (ROOT / "Source").glob("*.cs"))
    catalog = json.loads((data / "aa" / "catalog.json").read_text(encoding="utf-8-sig"))
    keys = base64.b64decode(catalog["m_KeyDataString"])
    addresses = set(re.findall(r'LoadAssetAsync<\w+>\(\s*"([^"]+)"', sources))
    assert addresses
    for key in addresses:
        assert key.encode() in keys, key
    print(f"Matched {len(addresses)} addresses to the local game catalog.")
    audio = list((data / "Audio").rglob("SoundbanksInfo.xml"))
    events = set(re.findall(r'PlaySound\(\s*"([^"]+)"', sources))
    if audio:
        available = b"\n".join(p.read_bytes() for p in audio)
        for event in events:
            assert b'Name="' + event.encode() + b'"' in available, event
        print(f"Matched {len(events)} sound events to local Wwise metadata.")
    else:
        print("No sound bank index found. Event names have not been verified.")


if __name__ == "__main__":
    if not __debug__:
        raise SystemExit("Run the verifier with Python assertions enabled.")
    if len(sys.argv) != 3:
        raise SystemExit("Usage: python Tests/package.py <archive.zip> <game_directory>")
    check_archive(Path(sys.argv[1]))
    check_game(Path(sys.argv[2]) / "Risk of Rain 2_Data" / "StreamingAssets")

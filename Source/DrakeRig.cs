using System;
using System.Collections.Generic;
using RoR2;
using UnityEngine;

namespace SkyTrio
{
    [DefaultExecutionOrder(300)]
    public sealed partial class DrakeRig : MonoBehaviour
    {
        public Renderer[] renderers;
        public Transform mouth;
        internal Vector3 AscentFace
        {
            get
            {
                var face = Vector3.Lerp(mouth.parent.position,mouth.position,.58f);
                // The camera can sample before LateUpdate on the reveal
                // frame. Recover the full-size pose around the scale pivot.
                float scale = (evolved ? mega : normal).localScale.x;
                if (scale > 0 && scale < 1)
                {
                    Vector3 pivot = transform.TransformPoint(SerpentPivot);
                    face = pivot + (face-pivot)/scale;
                }
                return face - AscentUp * (.08f + .10f*ascentRoar);
            }
        }
        public bool flying;
        public float ClawSide { get; private set; } = -1f;
        [SerializeField] private bool display;
        [SerializeField] private string species;
        [SerializeField] private Transform normal, mega, normalMouth, megaMouth;
        [SerializeField] private Transform[] normalBones, megaBones;

        private CharacterBody body;
        private CharacterModel model;
        private string move;
        private bool evolved, receivedFlip;
        internal void SecondJump() => StartNinjaFlip();
        internal Vector3 NinjaFace => data != null && bones[data.head] ? bones[data.head].position : transform.position + Vector3.up;
        internal void AlignBond(float elapsed)
        {
            castAge = elapsed;
        }
        private float castAge, duration, localReveal, speed, travelSpeed, lift, bank, pitch, yaw, phase;
        private SkinData data;
        private Transform[] bones;

        private static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name) { layer = parent.gameObject.layer };
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        public static DrakeRig Create(Transform parent, bool display, Material template, string species)
        {
            var rig = Child(parent, "SkyTrioRig").gameObject.AddComponent<DrakeRig>();
            rig.species = species;
            rig.display = display;
            var all = new List<Renderer>();
            rig.normal = rig.MakeForm(species, template, all, out rig.normalBones, out rig.normalMouth);
            if (species == "Rayquaza" || species == "Greninja")
            {
                rig.mega = rig.MakeForm(species == "Greninja" ? "Ash" : "Mega", template, all, out rig.megaBones, out rig.megaMouth);
                rig.mega.gameObject.SetActive(false);
            }
            rig.mouth = rig.normalMouth;
            rig.renderers = all.ToArray();
            return rig;
        }

        private Transform MakeForm(string key, Material template, List<Renderer> all,
            out Transform[] joints, out Transform origin)
        {
            var form = Child(transform, key);
            var skin = SkinData.Get(key, template);
            joints = new Transform[skin.rest.Length];
            for (int i = 0; i < joints.Length; i++)
            {
                var parent = skin.parent[i] < 0 ? form : joints[skin.parent[i]];
                joints[i] = Child(parent, skin.names[i]);
                joints[i].localPosition = skin.rest[i].position;
                joints[i].localRotation = skin.rest[i].rotation;
            }
            bool ninja = key == "Greninja" || key == "Ash";
            origin = Child(joints[ninja ? Array.IndexOf(skin.names,"right_hand") : skin.head], "CastOrigin");
            origin.localPosition = ninja ? Vector3.zero : key == "Dragonite" ? new Vector3(0,.1f,.47f)
                : key == "Haxorus" ? new Vector3(0,.01f,.402f)
                : key == "Arceus" ? new Vector3(0,.15f,.34f)
                : key == "Mega" ? new Vector3(0,-.08f,.45f) : new Vector3(0,-.05f,.56f);
            for (int i = 0; i < skin.meshes.Length; i++)
            {
                var part = Child(form, "Surface" + i).gameObject.AddComponent<SkinnedMeshRenderer>();
                if (key == "Ash" && i == 2) NinjaStarMesh = part;
                part.bones = joints;
                part.rootBone = joints[0];
                part.quality = SkinQuality.Bone4;
                part.sharedMesh = skin.meshes[i];
                part.sharedMaterial = skin.materials[i];
                var bounds = skin.bounds;
                // A fully extended serpent can point its tail several metres
                // behind or below the coiled bind pose, including on a dive.
                if (key == "Rayquaza" || key == "Mega") bounds = new Bounds(Vector3.up, Vector3.one * 12);
                else if (key == "Haxorus") bounds = new Bounds(Vector3.up,Vector3.one*6);
                else bounds.Expand(2.6f);
                part.localBounds = bounds;
                all.Add(part);
            }
            return form;
        }

        private void Start()
        {
            if (!display)
            {
                model = GetComponentInParent<CharacterModel>();
                body = GetComponentInParent<CharacterBody>();
                if (model && model.body) body = model.body;
            }
            SetMega(mega && body && body.HasBuff(species == "Greninja" ? SurvivorPack.BondBuff : SurvivorPack.MegaBuff));
        }

        public void SetMega(bool on)
        {
            evolved = on && mega;
            if (evolved) localReveal = Time.time + 1f;
            data = SkinData.Get(evolved ? (species == "Greninja" ? "Ash" : "Mega") : species);
            bones = evolved ? megaBones : normalBones;
            mouth = evolved ? megaMouth : normalMouth;
            if (!mega) return;
            normal.gameObject.SetActive(!evolved);
            mega.gameObject.SetActive(evolved);
        }

        public Bounds CinematicBounds
        {
            get
            {
                var form = evolved ? mega : normal;
                var box = (data ?? SkinData.Get(species)).bounds;
                var e = box.extents;
                var x = form.TransformVector(e.x,0,0);
                var y = form.TransformVector(0,e.y,0);
                var z = form.TransformVector(0,0,e.z);
                return new Bounds(form.TransformPoint(box.center), 2f * (Absolute(x) + Absolute(y) + Absolute(z)));
            }
        }
        private static Vector3 Absolute(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        public void Cast(string name, float seconds)
        {
            if (name == "Claw" || name == "Tail") ClawSide = -ClawSide;
            if (name == "Punch") impactAge = -1;
            move = name;
            duration = Mathf.Max(.05f, seconds);
            castAge = 0;
        }

        internal void EndBeam()
        {
            if (move == "Beam") move = null;
        }

        private void LateUpdate()
        {
            if (data == null || !normal) return;
            if (model && model.body && model.body != body)
            {
                body = model.body;
                sampled = false;
            }
            if (body) transform.position = body.footPosition;
            if (body && mega)
            {
                bool active = body.HasBuff(species == "Greninja" ? SurvivorPack.BondBuff : SurvivorPack.MegaBuff);
                if (active != evolved && (active || Time.time > localReveal)) SetMega(active);
            }
            if (body && species == "Greninja" && !body.hasEffectiveAuthority)
            {
                bool flip = body.HasBuff(SurvivorPack.FlipBuff);
                if (flip && !receivedFlip) StartNinjaFlip();
                receivedFlip = flip;
            }
            var motor = body ? body.characterMotor : null;
            var v = transform.InverseTransformDirection(PoseVelocity());
            var aim = body && body.inputBank ? transform.InverseTransformDirection(body.inputBank.aimDirection) : Vector3.forward;
            float dt = Time.deltaTime, blend = 1f - Mathf.Exp(-14f * dt);
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(aim.y,-1,1))*Mathf.Rad2Deg,-52,52),blend);
            yaw = Mathf.Lerp(yaw, Mathf.Clamp(Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg,-42,42),blend);
            bank = Mathf.Lerp(bank, Mathf.Clamp(-v.x,-15,15),blend);
            speed = Mathf.Lerp(speed, Mathf.Sqrt(v.x*v.x + v.z*v.z),blend);
            travelSpeed = Mathf.Lerp(travelSpeed, v.magnitude, blend);
            lift = Mathf.MoveTowards(lift, flying || (motor && !motor.isGrounded) ? 1 : 0, dt*6f);
            phase += dt * (2.65f + Mathf.Min(speed*.16f, 2.5f));
            // Match the camera cut on the same rendered frame, including
            // variable numbers of physics steps between render updates.
            castAge = inShot ? Mathf.Max(0, Time.time - ascentStart) : castAge + dt;
            // Channelled poses normally end with their state. Allow one small
            // physics/render offset and recover if the rig lost its owner.
            if (castAge >= duration + (move == "Beam" || move == "Ascent" ? .1f : 0)) move = null;
            float u = move != null ? Mathf.Clamp01(castAge/duration) : 0;
            if (species == "Dragonite") Dragon(u, dt, v);
            else if (species == "Greninja") Ninja(u,dt,v);
            else if (species == "Haxorus") AxeJaw(u,dt,v,transform.eulerAngles.y);
            else if (species == "Arceus") Deity(u, body && body.isSprinting, ArceusSpirit.Down(body));
            else Serpent(u, dt, v);
        }
    }
}

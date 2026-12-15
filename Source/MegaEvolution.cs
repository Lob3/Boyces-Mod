using System.Collections.Generic;
using EntityStates;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

namespace SkyTrio
{
    // Running on the networked Weapon machine sends this state to every peer.
    // Send one clock value rather than a stream of per-viewer camera positions.
    public sealed class MegaEvolution : StormSkill
    {
        internal const float Reveal = 2.65f, Length = 4.5f;
        protected override string Move => "Mega";
        protected override float Seconds => Length;
        private float start = -1f;
        private bool changed;
        private MegaShot shot;
        private RayAudio voice;
        private HashSet<CharacterBody> protectedPlayers;
        private float nextCheck;

        // The SkillDef requests PrioritySkill to enter. Once active, resist
        // interruptions until death or the normal exit to the main state.
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Death;

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(start >= 0f ? start : Run.FixedTimeStamp.now.t);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            float sent = reader.ReadSingle();
            start = float.IsNaN(sent) || float.IsInfinity(sent) ? -1f : sent;
        }

        public override void OnEnter()
        {
            base.OnEnter();
            float now = Run.FixedTimeStamp.now.t;
            if (start < 0f || start > now + .25f) start = now;
            float elapsed = Mathf.Clamp(now - start, 0f, Length);
            age = fixedAge = elapsed;
            if (rig) rig.SyncEvolution(elapsed);
            if (NetworkServer.active && elapsed < Length)
            {
                protectedPlayers = new HashSet<CharacterBody>();
                ProtectViewers();
            }
            if (elapsed >= Reveal) Evolve(false);
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null ||
                elapsed >= Length - .2f || !characterBody) return;
            var go = new GameObject("SkyTrio Mega Evolution");
            shot = go.AddComponent<MegaShot>();
            shot.Begin(characterBody, rig, start, elapsed);
            voice = RayAudio.Play(RayAudio.Cue.Evolution,characterBody,elapsed);
            if (voice == null && elapsed < .3f) Util.PlaySound("Play_obj_portalShaping_activate", gameObject);
        }

        protected override void Tick()
        {
            if (protectedPlayers != null && fixedAge >= nextCheck && fixedAge < Length && NetworkServer.active)
                ProtectViewers();
            if (!changed && fixedAge >= Reveal) Evolve(true);
            if (shot && fixedAge >= Length) shot.Close();
        }

        private void ProtectViewers()
        {
            // AI keeps running. Give newly arrived or revived players the
            // remaining protection without extending any viewer's deadline.
            nextCheck = fixedAge + .15f;
            float cover = Length - fixedAge + .65f;
            foreach (var other in CharacterBody.readOnlyInstancesList)
            {
                if (!other || (other != characterBody && !other.isPlayerControlled) ||
                    !other.healthComponent || !other.healthComponent.alive || !protectedPlayers.Add(other)) continue;
                other.AddTimedBuff(RoR2Content.Buffs.HiddenInvincibility, cover);
            }
        }

        private void Evolve(bool sound)
        {
            changed = true;
            if (!characterBody || !healthComponent || !healthComponent.alive) return;
            if (NetworkServer.active && !characterBody.HasBuff(SurvivorPack.MegaBuff))
                characterBody.AddBuff(SurvivorPack.MegaBuff);
            if (rig) rig.SetMega(true);
            if (voice == null && sound && !Application.isBatchMode) Util.PlaySound("Play_voidman_transform", gameObject);
        }

        public override void OnExit()
        {
            voice?.Stop();
            if (shot) shot.Close();
            base.OnExit();
        }
    }

    // Temporary scene object, independent of the visual rig being replaced.
    // It also has a local deadline in case the final state packet arrives late.
    public sealed class MegaShot : MonoBehaviour, ICameraStateProvider
    {
        private const float Reveal = MegaEvolution.Reveal, Length = MegaEvolution.Length;
        private static MegaShot director;
        // A team transformation takes priority over a private Ascent shot.
        // AttachCameras picks up the newly released viewport on its next pass.
        internal static bool EvolutionPlaying => director && director.ownsShot && !director.judgement;
        private readonly Dictionary<CameraRigController,CameraState> cameras =
            new Dictionary<CameraRigController,CameraState>();
        private CharacterBody body;
        private DrakeRig model;
        private float begin, clock, radius, turn, raised;
        private uint tieBreak;
        private bool closed, ownsShot, judgement;
        private Quaternion facing;
        private Vector3 focus;
        private EvolutionLight lightShow;
        private GUIStyle title;
        private float Elapsed => Mathf.Max(0f, Time.time - begin);

        internal void Begin(CharacterBody subject, DrakeRig modelRig, float stamp, float offset, bool judgementDay = false)
        {
            judgement = judgementDay;
            body = subject;
            model = modelRig;
            clock = stamp;
            begin = Time.time - offset;
            tieBreak = body.networkIdentity ? body.networkIdentity.netId.Value : 0u;
            var lead = model ? model.transform.forward : body.transform.forward;
            lead.y = 0;
            facing = Quaternion.LookRotation(lead.sqrMagnitude > .0001f ? lead : Vector3.forward);
            Reframe(true);
            // Earlier casts get priority. Identical timestamps resolve by network ID.
            // Never drop each viewer into the middle of a second concurrent shot.
            if (!director || director.closed || clock < director.clock ||
                (clock == director.clock && tieBreak < director.tieBreak))
            {
                if (director) director.Release();
                director = this;
                ownsShot = true;
                SelectAngle();
                AttachCameras();
            }
            if (!judgement) lightShow = new EvolutionLight(gameObject);
            DrawGeometry(offset);
        }

        private void Reframe(bool snap)
        {
            var bounds = model ? model.CinematicBounds :
                new Bounds(body.corePosition, new Vector3(2.8f,3.2f,2.8f));
            var anchor = bounds.center;
            float size = Mathf.Max(bounds.extents.y, Mathf.Max(bounds.extents.x,bounds.extents.z));
            if (!(size > .2f && size < 20f && (anchor - body.corePosition).sqrMagnitude <= 64f))
            {
                anchor = body.corePosition;
                size = 1.7f;
            }
            float follow = snap ? 1f : 1f - Mathf.Exp(-18f * Time.deltaTime);
            focus = Vector3.Lerp(focus,anchor,follow);
            radius = Mathf.Lerp(radius,Mathf.Clamp(size * 1.10f,1.5f,5.5f),follow);
        }

        private void AttachCameras()
        {
            foreach (var c in CameraRigController.readOnlyInstancesList)
            {
                if (!c || !c.isActiveAndEnabled || !c.sceneCam || c.cameraMode == null || c.hasOverride || c.isCutscene ||
                    c.doNotOverrideCameraState || cameras.ContainsKey(c) ||
                    (c.localUserViewer == null && !c.viewer && !c.targetBody)) continue;
                cameras.Add(c,c.currentCameraState);
                // A hard cut avoids flying across the map from a remote player's position.
                c.SetOverrideCam(this,0f);
            }
        }

        private void Release()
        {
            ownsShot = false;
            if (director == this) director = null;
            foreach (var pair in cameras)
            {
                var c = pair.Key;
                if (!c || !c.IsOverrideCam(this)) continue;
                // RoR2 matches the gameplay aim to currentCameraState when clearing
                // the override. Restore this viewer's live pose before it does that.
                c.currentCameraState = pair.Value;
                c.SetOverrideCam(null,0f);
            }
            cameras.Clear();
        }

        internal void Close()
        {
            if (closed) return;
            closed = true;
            Release();
            Destroy(gameObject);
        }

        private void OnDisable() { Release(); }
        private void OnDestroy()
        {
            Release();
            if (lightShow != null) lightShow.Dispose();
        }

        private void Update()
        {
            float t = Elapsed;
            if (!body || !body.isActiveAndEnabled || !body.healthComponent ||
                !body.healthComponent.alive || t >= Length)
            {
                Close();
                return;
            }
            Reframe(false);
            if (ownsShot && t < Length - .25f) AttachCameras();
            DrawGeometry(t);
        }

        private void DrawGeometry(float t)
        {
            transform.SetPositionAndRotation(focus,facing);
            transform.localScale = Vector3.one * radius;
            if (lightShow != null) lightShow.Paint(t);
        }

        private static float S(float a, float b, float t)
        {
            float x = Mathf.InverseLerp(a,b,t);
            return x*x*(3f-2f*x);
        }

        private Vector3 Angle(float yaw, float elevation)
            => facing * Quaternion.Euler(-elevation,yaw,0) * Vector3.forward;

        private float ClearDistance(Vector3 ray, float reach)
        {
            if (Physics.SphereCast(focus,.22f,ray,out var hit,reach,LayerIndex.world.mask,
                QueryTriggerInteraction.Ignore)) return Mathf.Max(.15f,hit.distance - .06f);
            return reach;
        }

        private void SelectAngle()
        {
            // Stay inside the front cone for the entire transformation. If a
            // wall is in front, first try lifting the lens above it.
            if (!judgement)
            {
                float clearance = -1f;
                for (int i=0; i<6; i++)
                {
                    float bearing = i<2 ? 0 : (i%2==0 ? 14 : -14);
                    float up = i==1 || i>=4 ? 17 : 0;
                    float reach = radius*3.35f;
                    float room = ClearDistance(Angle(bearing,up+5),reach)/reach - .04f*i;
                    if (room > clearance) { clearance = room; turn = bearing; raised = up; }
                    if (clearance > .98f) break;
                }
                return;
            }
            // Keep Judgement Day's much wider camera path.
            float best = -1f;
            for (int a=0; a<8; ++a)
            {
                float yaw = ((a+1)/2) * (a%2==1 ? -45f : 45f);
                float elevation = a >= 5 ? 18f : 0f;
                float score = 1f;
                for (int i=0; i<=5; i++)
                {
                    float reach = radius * 3.25f;
                    float fraction = ClearDistance(Angle(yaw-68f+23.2f*i,10f+elevation),reach)/reach;
                    score = Mathf.Min(score,fraction);
                }
                score -= a*.018f;
                if (score > best) { best = score; turn = yaw; raised = elevation; }
                if (best > .98f) break;
            }
        }

        // Remain on the face side of the captured heading. Light and shell
        // move around the subject while the camera pushes in and pulls back.
        internal static void EvolutionFrame(float t, out float yaw, out float elevation,
            out float distance, out float fov, out float bank, out float focusHeight)
        {
            yaw = bank = 0;
            if (t < 1.12f)
            {
                float push = S(.02f,1.06f,t);
                elevation = 7-6*push;
                distance = 2.90f-1.07f*push;
                fov = 52-12*push;
                focusHeight = .28f+.36f*push;
                return;
            }
            float compress = S(1.14f,Reveal,t);
            float burst = S(Reveal-.015f,Reveal+.32f,t);
            float settle = S(Reveal+.30f,Length-.10f,t);
            elevation = 8-6*compress+4*burst-3*settle;
            distance = 3.33f-.34f*compress-1.28f*burst+.45f*settle;
            fov = 55-5*compress+burst-9*settle;
            focusHeight = .025f-.014f*compress+.25f*burst+.064f*settle;
        }

        public void GetCameraState(CameraRigController cameraRigController, ref CameraState cameraState)
        {
            if (!ownsShot || !body || closed || !cameras.ContainsKey(cameraRigController)) return;
            // RoR2 passes the unmodified gameplay pose here, even while we're in control.
            if (cameraRigController.cameraMode != null && !cameraRigController.doNotOverrideCameraState)
                cameras[cameraRigController] = cameraState;
            float t = Elapsed;
            if (judgement)
            {
                // Sweep past the rim, follow the rising star, then cut wide
                // behind the caster as the columns converge on the battlefield.
                float open = S(0,1.58f,t), rise = S(1.65f,2.71f,t);
                float recoil = S(3.32f,3.52f,t) * (1-S(3.52f,4.42f,t));
                float pull = S(2.76f,4.4f,t);
                bool wide = t >= 2.76f;
                var direction = wide ? Angle(turn+151+24*pull,27+9*pull)
                    : Angle(turn-49+67*open,raised+11-20*open);
                float reach = wide ? 12 + 7*pull + recoil : 6.2f - 1.6f*open + 2*rise;
                var cam = cameraRigController.sceneCam;
                if (cam) reach /= Mathf.Clamp(cam.aspect,.5f,1);
                float room = ClearDistance(direction,reach);
                cameraState.position = focus + direction * room;
                var lookout = wide ? facing * (Vector3.forward * (4+4*pull))
                    : Vector3.up * (.4f*open + 13*rise*rise);
                cameraState.rotation = Quaternion.LookRotation(lookout-direction*room)
                    * Quaternion.Euler(0,0,wide ? -2*recoil : 4*Mathf.Sin(Mathf.PI*open));
                cameraState.fov = (wide ? 68+7*recoil : 51+10*rise) + 22*(1-room/reach);
                return;
            }
            EvolutionFrame(t,out float yaw,out float elevation,out float distance,
                out float fov,out float bank,out float focusHeight);
            var scene = cameraRigController.sceneCam;
            float aspect = scene ? Mathf.Clamp(scene.aspect,.5f,3f) : 1f;
            Vector3 view = Angle(turn+yaw,raised+elevation);
            float reachScale = radius*distance/Mathf.Min(1f,aspect);
            Vector3 offset = view*reachScale+Vector3.up*(focusHeight*radius);
            if (model && model.mouth && t < 1.12f)
            {
                // The coiled model's head is off the centreline of its bounds.
                Vector3 right = facing*Vector3.right;
                float headX = Vector3.Dot(model.mouth.parent.position-focus,right);
                offset += right*(Mathf.Clamp(headX,-radius*.4f,radius*.4f)*S(0,.78f,t));
            }
            float fraction = ClearDistance(offset.normalized,offset.magnitude)/offset.magnitude;
            cameraState.position = focus + offset*fraction;
            cameraState.rotation = Quaternion.LookRotation(-view)*Quaternion.Euler(0,0,bank);
            cameraState.fov = Mathf.Clamp(fov + (1f-fraction)*36f,39f,88f);
        }

        public bool IsUserLookAllowed(CameraRigController c) => !ownsShot;
        public bool IsUserControlAllowed(CameraRigController c) => !ownsShot;
        public bool IsHudAllowed(CameraRigController c) => !ownsShot;

        private void OnGUI()
        {
            if (!ownsShot || closed || Event.current.type != EventType.Repaint ||
                Time.timeScale <= 0 || cameras.Count == 0) return;
            float t = Elapsed;
            float bars = S(0,.23f,t)*(1f-S(4.08f,4.46f,t));
            float glint = judgement ? S(3.29f,3.35f,t)*(1-S(3.35f,3.64f,t))
                : S(2.48f,Reveal,t)*(1f-S(Reveal,2.98f,t));
            float text = judgement ? S(.32f,.61f,t)*(1-S(1.55f,1.9f,t)) : S(2.91f,3.19f,t)*(1f-S(4.03f,4.24f,t));
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) {
                    alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                    padding = new RectOffset(0,0,0,0), clipping = TextClipping.Clip
                };
                title.normal.textColor = Color.white;
            }
            var prior = GUI.color;
            foreach (var pair in cameras)
            {
                var camera = pair.Key;
                if (!camera || !camera.IsOverrideCam(this) || !camera.sceneCam) continue;
                var rect = camera.sceneCam.pixelRect;
                float x=rect.x, y=Screen.height-rect.yMax, w=rect.width, h=rect.height;
                float bar=h*(judgement ? .073f : .087f)*bars;
                GUI.color = new Color(.015f,.027f,.033f,.94f);
                GUI.DrawTexture(new Rect(x,y,w,bar), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x,y+h-bar,w,bar), Texture2D.whiteTexture);
                if (glint>0)
                {
                    GUI.color = new Color(1f,.94f,.62f,.32f*glint);
                    GUI.DrawTexture(new Rect(x,y+bar,w,h-2f*bar), Texture2D.whiteTexture);
                }
                if (text<=0) continue;
                title.fontSize = Mathf.RoundToInt(Mathf.Clamp(Mathf.Min(h*.037f,w*.047f),10,70));
                float cx=x+w*.5f, cy=judgement ? y+h*.86f : y+h-bar*.50f;
                string name = judgement ? "JUDGEMENT DAY" : "MEGA RAYQUAZA";
                float half = title.CalcSize(new GUIContent(name)).x*.5f + h*.025f;
                float line = Mathf.Min(w*.12f, Mathf.Max(0,w*.46f-half))*text;
                if (!judgement)
                {
                    // Frame the name in the lower matte, clear of the claws.
                    float cut = h*.008f*text;
                    GUI.color = new Color(.27f,1,.71f,text);
                    GUI.DrawTexture(new Rect(cx-half-line-cut*2,cy-cut*.5f,cut,cut),Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(cx+half+line+cut,cy-cut*.5f,cut,cut),Texture2D.whiteTexture);
                }
                GUI.color = new Color(1f,.81f,.35f,text);
                GUI.DrawTexture(new Rect(cx-half-line,cy,line,2),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx+half,cy,line,2),Texture2D.whiteTexture);
                GUI.color = new Color(0,.07f,.09f,.91f*text);
                GUI.Label(new Rect(x,cy-h*.05f+2,w,h*.1f),name,title);
                GUI.color = new Color(1f,.96f,.78f,text);
                GUI.Label(new Rect(x,cy-h*.05f,w,h*.1f),name,title);
            }
            GUI.color = prior;
        }
    }

    // All strands, glints, shell faces and shockwaves share one dynamic mesh.
    internal sealed class EvolutionLight : EvolutionGeometry
    {
        private readonly Mesh mesh;
        private readonly Material ink;

        internal EvolutionLight(GameObject go)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (!shader) shader = Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader) ink = new Material(shader) { mainTexture = Texture2D.whiteTexture };
            if (!ink && !StormFX.Tracer) return;
            mesh = new Mesh { name = "SkyTrio Aurora" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ink ? ink : StormFX.Tracer;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void Dispose()
        {
            if (mesh) Object.Destroy(mesh);
            if (ink) Object.Destroy(ink);
        }

        internal void Paint(float t)
        {
            if (!mesh) return;
            mesh.Clear();
            Build(t);
            if (points.Count==0) return;
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
        }
    }

    // Local-space geometry in units of the subject's radius. This part uses
    // managed math only, so it can also run outside Unity in the mesh test.
    internal class EvolutionGeometry
    {
        private const float Reveal = MegaEvolution.Reveal;
        private const float Tau = Mathf.PI * 2f;
        private static readonly Color Violet = new Color(.55f,.14f,1f);
        private static readonly Color Ice = new Color(.93f,.98f,1f);
        private static readonly Color Mint = new Color(.14f,1f,.74f);
        private static readonly Color Gold = new Color(1f,.73f,.17f);
        private static readonly Color Core = new Color(1f,.99f,.80f);
        protected readonly List<Vector3> points = new List<Vector3>(10400);
        protected readonly List<Color32> colors = new List<Color32>(10400);
        protected readonly List<Vector2> uv = new List<Vector2>(10400);
        protected readonly List<int> indices = new List<int>(15600);

        // The supplied axes are already normalized.
        private static Quaternion Spin(float degrees, Vector3 axis)
        {
            float halfAngle = degrees * (.5f * Mathf.Deg2Rad);
            Vector3 v = axis * Mathf.Sin(halfAngle);
            return new Quaternion(v.x, v.y, v.z, Mathf.Cos(halfAngle));
        }

        private void Point(Vector3 p, Color color)
        {
            points.Add(p);
            colors.Add(color);
            uv.Add(new Vector2(.5f,.5f));
        }

        private void Triangle(int i, int j, int k)
        {
            indices.Add(i);
            indices.Add(j);
            indices.Add(k);
        }

        private void Ribbon(Vector3 a, Vector3 b, Vector3 wa, Vector3 wb, Color color, float alpha)
        {
            color.a = Mathf.Clamp01(alpha);
            int n = points.Count;
            Point(a-wa,color); Point(a+wa,color);
            Point(b-wb,color); Point(b+wb,color);
            Triangle(n,n+1,n+2);
            Triangle(n+2,n+1,n+3);
        }

        private static Vector3 Ring(float angle)
            => new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));

        private static float Phase(float low, float high, float t) => Mathf.InverseLerp(low,high,t);

        // Violet comets carry the light into three tilted orbits. They
        // weave around the dark shell, then whip apart as it opens.
        private static Vector3 Orbit(float t, float u, int k, float burst)
        {
            float turn = k*Tau/3 + 2.6f*t + 1.14f*t*t - u*4.76f;
            float split = k==0 ? 1f : -1f;
            float tilt = Mathf.Lerp(58f,17f,burst);
            var plane = Spin((k-1)*tilt+9f*t,Vector3.forward) *
                Spin(split*(13f+22f*Mathf.Sin(t*2.8f+k)),Vector3.right);
            float r = 1.96f - .77f*Phase(.38f,1.71f,t) + 2.3f*burst;
            return plane*Ring(turn)*r + Vector3.up*(.46f*split*burst);
        }

        private void Spiral(float t)
        {
            float burst = Phase(Reveal-.07f,Reveal+.56f,t);
            float fade = Phase(.09f,.57f,t)*(1f-Phase(Reveal+.14f,Reveal+.57f,t));
            if (fade<=0) return;
            for (int k=0;k<3;k++)
            {
                float extent = Phase(.08f+k*.085f,1.2f,t);
                if (extent<=0) continue;
                Color c = Color.Lerp(k==1 ? new Color(.99f,.28f,.88f) : Violet,
                    k==2 ? new Color(1,.80f,.39f) : new Color(.22f,.84f,1f),Phase(2.43f,2.73f,t));
                Vector3 head = Orbit(t,0,k,burst);
                Vector3 last = head, prior = Vector3.zero;
                for (int i=1;i<=56;i++)
                {
                    float u = i/56f;
                    Vector3 p = Orbit(t,extent*u,k,burst);
                    float taper = Mathf.Sqrt(1-u);
                    Vector3 w = Vector3.Cross(p-last,Vector3.forward).normalized*
                        ((.031f-.013f*burst)*taper*fade);
                    if (i==1) prior = w;
                    Ribbon(last,p,prior*2.45f,w*2.45f,c,.20f*fade*taper);
                    Ribbon(last,p,prior,w,c,.91f*fade*taper);
                    Ribbon(last,p,prior*.32f,w*.32f,Ice,.90f*fade*taper);
                    prior=w;
                    last=p;
                }
                Halo(head,.18f*fade,Ice,c,.94f*fade);
            }
        }

        // Feather the colour at each edge. The same indexed fan forms
        // both the point lights and the warm haze behind the silhouette.
        private void Halo(Vector3 center,float r,Color inner,Color outer,float alpha)
        {
            int n=points.Count;
            inner.a=alpha;
            outer.a=0;
            Point(center,inner);
            for (int i=0;i<=20;i++)
            {
                float a = Tau*i/20;
                Vector3 ray = new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                var tint = Color.Lerp(inner,outer,.76f);
                tint.a = .69f*alpha;
                Point(center+ray*r*.37f,tint);
                Point(center+ray*r,outer);
                if(i==0) continue;
                int j=n+i*2-1;
                Triangle(n,j,j+2);
                Triangle(j,j+1,j+2);
                Triangle(j+1,j+3,j+2);
            }
        }

        private void Corona(float t)
        {
            float fade = Phase(.92f,1.26f,t)*(1-Phase(Reveal+.04f,Reveal+.53f,t));
            if (fade<=0) return;
            var red = new Color(.62f,.074f,.12f);
            var magenta = new Color(.95f,.24f,.83f);
            Halo(Vector3.back*1.10f,5.3f,red,new Color(.17f,.01f,.14f),.93f*fade);
            Halo(Vector3.back*.32f,1.92f,Ice,magenta,fade);
            // Feather both edges so the crown dissolves with the shell.
            fade *= Phase(1.08f,1.4f,t)*(1-Phase(Reveal,Reveal+.29f,t));
            if (fade<=0) return;
            for(int i=0;i<80;i++)
            {
                float a=Tau*i/80f, b=Tau*(i+1)/80f;
                Vector3 p=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                Vector3 q=new Vector3(Mathf.Cos(b),Mathf.Sin(b),0);
                float radius=1.25f+.11f*Mathf.Sin(a*7+6*t)+.08f*Mathf.Sin(a*17-4*t);
                var center=Vector3.back*.20f;
                int j=points.Count;
                Color edge=Color.Lerp(magenta,Ice,.6f+.4f*Mathf.Sin(3*a+t*4));
                edge.a=fade;
                Point(center+p*.99f,edge); Point(center+q*.99f,edge);
                edge.a=0;
                Point(center+p*radius,edge); Point(center+q*radius,edge);
                Point(center+p*.64f,edge); Point(center+q*.64f,edge);
                Triangle(j,j+4,j+1); Triangle(j+1,j+4,j+5);
                Triangle(j,j+1,j+2); Triangle(j+2,j+1,j+3);
            }
        }

        // Reflect a moving amber key light and a cool overhead strip on
        // the obsidian facets. Colour is baked per vertex for the unlit mesh.
        private static Color Crystal(Vector3 normal,float t,float seed,float white,float opening)
        {
            float phase = 3.8f*t;
            float spec = Mathf.Clamp01(Vector3.Dot(normal,
                new Vector3(.76f*Mathf.Sin(phase),.54f,.83f).normalized));
            float rim = 1-Mathf.Abs(normal.z);
            float strip = Mathf.Clamp01(1-9*Mathf.Abs(normal.y+.31f*normal.x-.53f-.08f*Mathf.Sin(phase)));
            Color dark = Color.Lerp(new Color(.045f,.014f,.105f),new Color(.36f,.076f,.085f),
                seed*.64f+.36f*normal.y);
            Color c = Color.Lerp(dark,Violet,.62f*rim*rim);
            c = Color.Lerp(c,new Color(1f,.58f,.17f),Mathf.Pow(spec,13f)+.59f*strip);
            c = Color.Lerp(c,Core,Mathf.Pow(spec,40f)+.22f*strip+.56f*opening);
            return Color.Lerp(c,Ice,white);
        }

        private static Vector3 Corner(int ring, int j)
        {
            float pitch = Mathf.PI*(ring/11f-.5f);
            return Ring(Tau*(j+.5f*(ring%2))/20f)*Mathf.Cos(pitch) + Vector3.up*Mathf.Sin(pitch);
        }

        private void Facet(Vector3 a, Vector3 b, Vector3 c, int id, float t)
        {
            Vector3 mean=(a+b+c)/3f;
            float seed=(id*37%443)/443f;
            float charge=Phase(1.05f,1.49f,t);
            float power=Phase(2.12f,Reveal,t);
            float u=Phase(Reveal,Reveal+.54f+seed*.38f,t);
            if (u>=1 || charge<=0) return;
            float size=1.02f+.08f*Mathf.Sin(Mathf.PI*charge)-.045f*power;
            Vector3 center=mean*size;
            Quaternion spin=Quaternion.identity;
            if (u>0)
            {
                center+=mean.normalized*((1.45f+seed*2.1f)*u*(2-u))+Vector3.up*u*(.8f-1.65f*u);
                spin=Spin((195f+seed*355f)*u,(c-a).normalized);
            }
            float scale=size*(.62f+.382f*charge-.043f*power)*(1-u)*(1-u);
            float white=1-Phase(1.50f+seed*.13f,1.89f+seed*.12f,t);
            float opening=Phase(Reveal-.16f,Reveal+.02f,t);
            float fade=charge*(1-u);
            int n=points.Count;
            var flat=mean.normalized;
            PanelPoint(a,mean,center,flat,spin,scale,seed,t,white,opening,fade);
            PanelPoint(b,mean,center,flat,spin,scale,seed,t,white,opening,fade);
            PanelPoint(c,mean,center,flat,spin,scale,seed,t,white,opening,fade);
            Triangle(n,n+1,n+2);
            if(power>0)
            {
                var first=points[n]; var second=points[n+1];
                Vector3 edge=Vector3.Cross(second-first,mean).normalized*(.006f*fade*power);
                Ribbon(first,second,edge,edge,seed>.57f ? Gold : Core,fade*power);
            }
        }

        private void PanelPoint(Vector3 corner,Vector3 mean,Vector3 center,Vector3 flat,Quaternion spin,
            float scale,float seed,float t,float white,float opening,float fade)
        {
            var c=Crystal(Vector3.Lerp(corner,flat,.40f).normalized,t,seed,white,opening);
            c.a=fade;
            Point(center+spin*((corner-mean)*scale),c);
        }

        private void Shell(float t)
        {
            if (t<=1.05f || t>=Reveal+.92f) return;
            // Transparent materials have no depth writes. Draw the far
            // hemisphere first to keep the gold reflections on the front.
            for (int pass=0;pass<2;pass++)
            for (int i=0;i<11;i++)
            for (int j=0;j<20;j++)
            {
                var a=Corner(i,j);
                var b=Corner(i,j+1);
                if ((a.z+b.z>0)!=(pass==1)) continue;
                var c=Corner(i+1,j);
                var d=Corner(i+1,j+1);
                int k=(i*20+j)*2;
                if (i%2==1) { var temp=a; a=b; b=temp; temp=c; c=d; d=temp; }
                if (i>0) Facet(a,b,c,k,t);
                if (i<10) Facet(c,d,b,k+1,t);
            }
        }

        private void Sparks(float t)
        {
            float burst = Phase(Reveal,4.23f,t);
            float fade = Phase(.08f,.68f,t)*(1f-burst*burst);
            if (fade<=0) return;
            for (int i=0; i<90; i++)
            {
                float seed = (i*53%97)/97f;
                float rate = .32f+seed*.42f;
                float wind = Mathf.Min(t,Reveal);
                float age = Mathf.Repeat(rate*wind+i*.618034f,1f);
                float angle = Tau*(i*.381966f+wind*rate);
                Vector3 rad = Ring(angle);
                float h = age*2f-1f;
                Vector3 spot = rad*((1.15f+.54f*(1f-seed))*Mathf.Sqrt(1f-h*h)) + Vector3.up*h;
                Vector3 tangent = Vector3.Cross(Vector3.up,rad);
                Vector3 drift = tangent+Vector3.up*.34f;
                if (burst>0)
                {
                    drift = spot.normalized;
                    spot += drift*((2.1f+seed)*burst*(2f-burst)) - Vector3.up*(1.2f*burst*burst);
                }
                float shine = fade*Mathf.Sin(Mathf.PI*age);
                Vector3 end = spot + drift*((.035f+seed*.078f)*shine);
                var color = i%3==0 ? Gold : t < Reveal ? Color.Lerp(Violet,Ice,seed) : Core;
                float width = .014f*shine;
                Ribbon(spot,end,Vector3.up*width,Vector3.zero,color,shine);
                Ribbon(spot,end,tangent*width,Vector3.zero,color,shine);
                Ribbon(spot,end,rad*width,Vector3.zero,color,shine);
            }
        }

        private void Shockwave(float t, float tilt, Color color)
        {
            float u = Phase(0f,.89f,t);
            if (u<=0 || u>=1f) return;
            float span = .86f+3.4f*u*(2f-u);
            float width = .052f*(1f-u);
            var rotate = Spin(8f,Vector3.right)*Spin(tilt,Vector3.forward);
            Vector3 previous = rotate*Vector3.forward;
            Vector3 level = Vector3.up*(.17f-u*.42f);
            for (int i=1; i<=72; i++)
            {
                Vector3 p = rotate*Ring(i*Tau/72f);
                var a = level+previous*span;
                var b = level+p*span;
                Ribbon(a,b,previous*width,p*width,color,.88f*(1f-u));
                Ribbon(a,b,Vector3.up*width*.39f,Vector3.up*width*.39f,Core,1f-u);
                previous = p;
            }
        }

        // Thread gold light across the darkening crystal.
        // Each fork grows from a fixed seed, so pausing or seeking the
        // shared clock doesn't cause the pattern to flicker between frames.
        private void Fractures(float t)
        {
            float fade = Phase(2.05f,2.42f,t)*(1-Phase(Reveal,Reveal+.12f,t));
            if (fade<=0) return;
            for (int k=0;k<9;k++)
            {
                float run = Phase(2.07f+.055f*(k%5),Reveal-.02f,t);
                float baseAngle = k*Tau/9;
                float direction = k%2==0 ? 1 : -1;
                Vector3 last = Vector3.zero;
                for (int j=0;j<=14;j++)
                {
                    float u = Mathf.Min(j/14f,run);
                    float lat = direction*(u*2.16f-1.19f);
                    float zig = .11f*Mathf.Sin(12.21f*k+j*4.43f);
                    float angle = baseAngle+zig+.32f*u;
                    Vector3 p = (Ring(angle)*Mathf.Cos(lat)+Vector3.up*Mathf.Sin(lat))*1.071f;
                    if (j>0)
                    {
                        Vector3 width = Vector3.Cross(p,last).normalized*(.012f+.009f*run);
                        Ribbon(last,p,width*3,width*3,Gold,.27f*fade);
                        Ribbon(last,p,width,width,Core,fade);
                    }
                    last = p;
                    if (u>=run) break;
                }
            }
        }

        private void Rays(float t)
        {
            // Behind the silhouette, stretch the burst into a crown, then
            // clear the face before the name becomes fully visible.
            float u = Phase(Reveal-.06f,Reveal+.83f,t);
            if (u<=0 || u>=1) return;
            float shine = Mathf.Sin(Mathf.PI*Mathf.Sqrt(u));
            Vector3 origin = new Vector3(0,.16f,-.62f);
            for (int i=0;i<36;i++)
            {
                float seed = (i*17%37)/37f;
                float a = Tau*(i+seed*.48f)/36f+.12f*u;
                Vector3 ray = new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                Vector3 width = Vector3.Cross(ray,Vector3.forward)*(.056f*shine);
                Vector3 start = origin + ray*(.33f+1.3f*u*u);
                Vector3 end = origin + ray*(.38f+(1.1f+seed*2.56f)*u*(2-u));
                Ribbon(start,end,width*2.5f,Vector3.zero,i%3==1?Gold:Mint,.28f*shine);
                Ribbon(start,end,width*.39f,Vector3.zero,Core,.87f*shine);
            }
        }

        // Two tapered rainbow ribbons float up from the brow. Their ink
        // edges, highlights and sparks share the shell's transparent mesh.
        private static Color Spectrum(float u)
        {
            var blue = new Color(.09f,.68f,1f);
            var yellow = new Color(1f,.94f,.17f);
            if (u < .25f) return Color.Lerp(new Color(.65f,.27f,1f),blue,u*4);
            if (u < .50f) return Color.Lerp(blue,Mint,u*4-1);
            if (u < .75f) return Color.Lerp(Mint,yellow,u*4-2);
            return Color.Lerp(yellow,new Color(1f,.14f,.23f),u*4-3);
        }

        private void Emblem(float t)
        {
            if (t <= 3.00f || t >= 4.36f) return;
            float rise = Mathf.SmoothStep(0,1,Phase(3.00f,3.79f,t));
            float show = Mathf.SmoothStep(0,1,Phase(3.00f,3.24f,t));
            float fade = 1-Mathf.SmoothStep(0,1,Phase(4.04f,4.36f,t));
            float alpha = show*fade;
            float scale = show*(.66f+.12f*Mathf.Sin(rise*Mathf.PI));
            var middle = new Vector3(0,.465f+.16f*rise+.028f*(1-fade),.56f+.025f*rise);
            var tilt = Spin(-11+18*(1-rise),Vector3.forward);
            var ink = new Color(.08f,.025f,.18f);
            for (int strand=0; strand<2; ++strand)
            {
                float sign = strand==0 ? 1 : -1;
                Vector3 last = default, width = default;
                for (int i=0; i<=32; ++i)
                {
                    float u = i/32f;
                    float angle = Tau*(u-.5f)*1.18f;
                    float x = -sign*.082f*Mathf.Sin(angle);
                    float y = .33f*(u-.5f);
                    var p = middle + tilt*new Vector3(x,y,0)*scale;
                    float h = Mathf.Sin(Mathf.PI*u);
                    float r = scale*(.021f+.013f*(1-sign*Mathf.Sin(Tau*u)))*Mathf.Sqrt(Mathf.Max(0,h));
                    var w = tilt*new Vector3(1,sign*1.84f*Mathf.Cos(angle),0).normalized*r;
                    if (i>0)
                    {
                        var c = Spectrum(strand==0 ? u : 1-u);
                        Ribbon(last,p,width*1.86f,w*1.86f,c,.14f*alpha);
                        Ribbon(last,p,width*1.18f,w*1.18f,Core,.95f*alpha);
                        Ribbon(last,p,width*1.10f,w*1.10f,ink,alpha);
                        Ribbon(last,p,width*.88f,w*.88f,c,alpha);
                        Ribbon(last+width*.49f,p+w*.49f,width*.12f,w*.12f,Core,.83f*alpha);
                    }
                    last = p;
                    width = w;
                }
            }
            for (int j=0; j<6; ++j)
            {
                float a = Tau*j/6+.62f*rise;
                var p = middle + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0)*(.11f+.05f*rise);
                float size = .017f*alpha*(.64f+.36f*Mathf.Sin(13*t+3*j));
                Ribbon(p-Vector3.up*size,p,Vector3.zero,Vector3.right*(size*.22f),Core,alpha);
                Ribbon(p,p+Vector3.up*size,Vector3.right*(size*.22f),Vector3.zero,Core,alpha);
                Ribbon(p-Vector3.right*size,p+Vector3.right*size,Vector3.up*(size*.08f),Vector3.up*(size*.08f),Gold,alpha);
            }
        }

        protected void Build(float t)
        {
            points.Clear(); colors.Clear(); indices.Clear(); uv.Clear();
            Corona(t);
            Shell(t);
            Fractures(t);
            Rays(t);
            Spiral(t);
            Sparks(t);
            Shockwave(t-Reveal,-23f,new Color(.24f,.73f,1f));
            Shockwave(t-Reveal-.09f,29f,new Color(.72f,.43f,1f));
            Emblem(t);
        }
    }
}

using System.Collections.Generic;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

namespace SkyTrio
{
    public sealed class Swift : StormSkill
    {
        protected override string Move => "Swift";
        protected override float Seconds => 1f / (7 * Mathf.Clamp(attackSpeedStat,.5f,3f));

        public override void OnEnter()
        {
            base.OnEnter();
            var volley = characterBody.GetComponent<SwiftStars>();
            if (volley) volley.Fire(Muzzle, GetAimRay().direction, damageStat * .45f,
                NetworkServer.active && RollCrit(), HitType(DamageSource.Secondary));
        }
    }

    // The projectile outlives the short firing state. Each peer animates it
    // locally. Only the server rolls critical hits and resolves contact.
    public sealed class SwiftStars : MonoBehaviour
    {
        private sealed class Star
        {
            internal CharacterBody target;
            internal Vector3 position, velocity;
            internal float age, damage;
            internal bool crit;
            internal DamageTypeCombo source;
        }
        private CharacterBody body;
        private readonly List<Star> shots = new List<Star>();
        private int sequence;
        private Mesh mesh;
        private Material material;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> indices = new List<int>();
        private void Awake() => body = GetComponent<CharacterBody>();

        private bool Enemy(CharacterBody other)
        {
            if (!other || other == body || !other.teamComponent || !other.healthComponent ||
                !other.healthComponent.alive || other.isPlayerControlled || !body.teamComponent) return false;
            var team = other.teamComponent.teamIndex;
            return team > TeamIndex.Neutral && team != body.teamComponent.teamIndex &&
                TeamMask.GetEnemyTeams(body.teamComponent.teamIndex).HasTeam(team);
        }

        private CharacterBody Seek(Vector3 origin, Vector3 aim)
        {
            CharacterBody best = null;
            float bestScore = float.NegativeInfinity;
            foreach (var enemy in CharacterBody.readOnlyInstancesList)
            {
                if (!Enemy(enemy)) continue;
                var offset = enemy.corePosition - origin;
                float distance = offset.magnitude;
                if (distance > 100) continue;
                float alignment = Vector3.Dot(aim,offset.normalized);
                if (alignment < .1f && distance > 5) continue;
                float score = alignment * 85 - distance * .36f;
                if (score <= bestScore) continue;
                best = enemy;
                bestScore = score;
            }
            return best;
        }

        internal void Fire(Vector3 origin, Vector3 aim, float damage, bool crit, DamageTypeCombo source)
        {
            float side = (++sequence % 2 == 0 ? 1 : -1);
            Vector3 arc = Vector3.Cross(Vector3.up,aim).normalized * side + Vector3.up * .62f;
            shots.Add(new Star { position=origin, velocity=(aim + arc*.51f).normalized*45,
                damage=damage, crit=crit, source=source, target=Seek(origin,aim) });
        }

        internal static Vector3 Steer(Vector3 velocity, Vector3 delta, float age, float dt)
        {
            float attraction = Mathf.Lerp(9,40,Mathf.Clamp01(age*3));
            float speed = Mathf.Lerp(45,92,Mathf.Clamp01(age*2));
            return Vector3.Lerp(velocity,delta.normalized*speed,1-Mathf.Exp(-attraction*dt));
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            for (int i=shots.Count-1; i>=0; --i)
            {
                var s=shots[i];
                s.age+=dt;
                if (s.age>2 || !body) { shots.RemoveAt(i); continue; }
                if (s.target && !Enemy(s.target)) s.target=null;
                if (!s.target && s.age<.4f) s.target=Seek(s.position,s.velocity.normalized);
                if (s.target)
                {
                    var delta=s.target.corePosition-s.position;
                    s.velocity=Steer(s.velocity,delta,s.age,dt);
                    if (delta.magnitude <= Mathf.Max(.42f,s.target.radius)+s.velocity.magnitude*dt)
                    {
                        shots.RemoveAt(i);
                        Hit(s);
                        continue;
                    }
                }
                s.position+=s.velocity*dt;
            }
        }

        private void Hit(Star s)
        {
            if (!NetworkServer.active || !Enemy(s.target)) return;
            var victim=s.target.gameObject;
            var hit=new DamageInfo { attacker=gameObject, inflictor=gameObject, damage=s.damage,
                position=s.target.corePosition, crit=s.crit, procCoefficient=.3f, damageType=s.source };
            s.target.healthComponent.TakeDamage(hit);
            if (hit.rejected || !GlobalEventManager.instance) return;
            GlobalEventManager.instance.OnHitEnemy(hit,victim);
            GlobalEventManager.instance.OnHitAll(hit,victim);
        }

        private void Point(Vector3 p, Color32 tint)
        {
            vertices.Add(p);
            colors.Add(tint);
        }

        private void LateUpdate()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || shots.Count==0) return;
            if (!mesh)
            {
                var shader=Shader.Find("Sprites/Default");
                if (!shader) return;
                material=new Material(shader) { mainTexture=Texture2D.whiteTexture };
                mesh=new Mesh { name="Swift" };
                mesh.MarkDynamic();
            }
            vertices.Clear(); colors.Clear(); indices.Clear();
            var gold=new Color32(255,181,36,255);
            var ivory=new Color32(255,253,184,255);
            foreach (var s in shots)
            {
                var axis=s.velocity.normalized;
                var right=Vector3.Cross(Mathf.Abs(axis.y)>.95f ? Vector3.forward : Vector3.up,axis).normalized;
                var up=Vector3.Cross(axis,right);
                // A faceted five-point star with a tapered trail. The two
                // pyramids give the silhouette thickness when viewed side-on.
                int n=vertices.Count;
                Point(s.position+axis*.145f,ivory);
                Point(s.position-axis*.145f,ivory);
                for (int j=0;j<10;j++)
                {
                    float a=j*Mathf.PI*.2f+s.age*7;
                    Point(s.position+(right*Mathf.Cos(a)+up*Mathf.Sin(a))*(j%2==0 ? .39f : .16f), j%2==0 ? ivory : gold);
                    int p=n+2+j, q=n+2+(j+1)%10;
                    indices.Add(n); indices.Add(p); indices.Add(q);
                    indices.Add(n+1); indices.Add(q); indices.Add(p);
                }
                Point(s.position-axis*2.1f,new Color32(255,145,21,0));
                for (int j=0;j<2;j++)
                {
                    var v=(j==0 ? right : up)*.105f;
                    Point(s.position+v,gold); Point(s.position-v,gold);
                    indices.Add(n+12); indices.Add(n+13+j*2); indices.Add(n+14+j*2);
                }
            }
            mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
            Graphics.DrawMesh(mesh,Matrix4x4.identity,material,0,null,0,null,ShadowCastingMode.Off,false);
        }

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }
    }
}


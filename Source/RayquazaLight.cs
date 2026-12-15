using UnityEngine;

namespace SkyTrio
{
    // All coordinates are in world space. StormRibbons owns the renderers
    // and point buffer. No effect spawns a second attack or alters aim.
    internal static class RayquazaLight
    {
        private const float Tau = Mathf.PI*2;
        internal const int ChargeCount = 9, FlareCount = 21, SurgeCount = 19;
        internal const int BurstCount = 41, MarkCount = 9, SkySparkCount = 5;
        internal const float BurstDuration = .94f;
        internal const float SkySparkStart = Balance.AscentApex - .16f;
        internal const float SkySparkDuration = Balance.AscentReveal - SkySparkStart;
        internal const float SurgeStart = Balance.AscentRoar;
        internal const float SurgeDuration = Balance.AscentPass - SurgeStart;
        private const float RiseTime = Balance.MarkTime-Balance.MeteorLaunch;
        internal const float FlareDuration = RiseTime+.26f;

        private static Vector3 Radial(Vector3 u, Vector3 v, float angle) =>
            u*Mathf.Cos(angle)+v*Mathf.Sin(angle);

        internal static Vector3 MeteorOrigin(Vector3 burst, Vector3 victim)
        {
            // Nearby meteors visibly split at a common point. Keep distant
            // strikes overhead, even on levels with high platforms.
            Vector3 delta = burst-victim;
            float rise = Mathf.Clamp(delta.y,16,40);
            delta.y = 0;
            return victim+Vector3.up*rise+Vector3.ClampMagnitude(delta,32);
        }

        internal static Color Flare(Vector3[] line, Vector3 from, Vector3 to, float t,
            int j, bool charge, out float width)
        {
            float time = t*FlareDuration;
            float rise = charge ? 0 : Mathf.Clamp01(time/RiseTime);
            float burst = charge ? 0 : Mathf.Clamp01((time-RiseTime)/.26f);
            float power = charge ? Mathf.SmoothStep(.05f,1,t) : 1-burst;
            float radius = (.41f+.36f*rise+1.24f*burst)*power;
            Vector3 center = Vector3.Lerp(from,to,rise*(.48f+.52f*rise));
            Vector3 up = Vector3.up;
            if (j<3)
            {
                // Interlocking layers keep the hot core visible from any view.
                Vector3 u = j==0 ? Vector3.right : Vector3.forward;
                Vector3 v = j==1 ? Vector3.right : up;
                for(int k=0;k<line.Length;k++)
                    line[k] = center+Radial(u,v,Tau*k/(line.Length-1))*radius*(.36f+.16f*j);
                width = (1.08f+.21f*j)*radius;
                return j==0 ? new Color(1,1,.84f) : j==1 ? new Color(1,.69f,.12f,.76f) : new Color(1,.21f,.03f,.30f);
            }
            float lane = (j-3)*2.399963f;
            float seed = (j*13%17)/17f;
            bool hot = j%3==0;
            for(int k=0;k<line.Length;k++)
            {
                float s = (float)k/(line.Length-1);
                if (charge)
                {
                    var ray = Radial(Vector3.right,Vector3.forward,lane+1.7f*t+.58f*s);
                    line[k] = center+(ray+up*(seed*1.4f-.48f))*s*(2.5f-1.9f*power);
                }
                else
                {
                    // Thin strands spiral up behind the flare. At the mark
                    // each follows its own arc away from the crown.
                    var ray = Radial(Vector3.right,Vector3.forward,lane+(rise*6+s*2)*(1-burst));
                    float sweep = Mathf.Min(1,rise*3);
                    float arc = burst*(1.4f-.9f*s);
                    float spread = (1-burst)*s*(.35f+seed)*sweep + arc*(6+seed*9);
                    float drop = s*Mathf.Min(9,24*rise)*(1-burst) + arc*(arc*9-3);
                    line[k] = center + ray*spread - up*drop;
                }
            }
            width = charge ? .13f*power : power*(.11f+seed*.16f+burst*.6f);
            return hot ? new Color(1,.92f,.51f,power) : new Color(1,.28f+seed*.32f,.035f,power);
        }

        // Seen from below, two long glints cross at the instant the body
        // vanishes. A shorter second pulse telegraphs the return.
        internal static Color SkySpark(Vector3[] line, Vector3 center, float t, int j, out float width)
        {
            const float apex = (Balance.AscentApex-SkySparkStart)/SkySparkDuration;
            float peak = 1-Mathf.SmoothStep(0,1,Mathf.Abs(t-apex)/apex);
            float returnPeak = 1-Mathf.SmoothStep(0,1,Mathf.Abs(t-.88f)/.12f);
            float hold = .42f*Mathf.SmoothStep(0,1,t/apex)*(1-Mathf.SmoothStep(0,1,(t-.85f)/.15f));
            float light = Mathf.Max(hold,peak+.8f*returnPeak);
            var axis = j==0 ? Vector3.up : Radial(Vector3.right,Vector3.forward,(j-1)*Tau/8);
            float span = (j==1 ? 3.9f : j==3 || j==0 ? 2.9f : 1.4f)*light;
            for (int k=0;k<line.Length;k++)
                line[k] = center+axis*((2f*k/(line.Length-1)-1)*span);
            width = (j==1 || j==3 ? .33f : .21f)*light;
            return j==2 || j==4 ? new Color(.36f,1,.69f,light) :
                j==0 ? new Color(1,.81f,.3f,light) : new Color(1,1,.92f,light);
        }

        // Three intersecting orbits carry paired highlights toward the lock.
        // The last white flash hands off to the expanding shock fronts.
        internal static Color Mark(Vector3[] line, Vector3 center, float t, int j, out float width)
        {
            int ring = j%3;
            float power = Mathf.SmoothStep(0,1,t*8);
            float flash = Mathf.SmoothStep(0,1,(t-.82f)/.18f);
            float radius = 2.6f-1.1f*t-1.26f*Mathf.SmoothStep(0,1,(t-.72f)/.28f);
            Vector3 u = Radial(Vector3.right,Vector3.forward,ring*Tau/3+1.6f*t);
            Vector3 v = Vector3.up*.8f+Vector3.Cross(u,Vector3.up)*.6f;
            float phase = t*(4+6*t)+ring+(j>=6 ? Mathf.PI : 0);
            for (int k=0;k<line.Length;k++)
            {
                float s = (float)k/(line.Length-1);
                line[k] = center+Radial(u,v,j<3 ? Tau*s : phase+1.3f*s)*radius;
            }
            width = power*((j<3 ? .047f : .105f)+.24f*flash);
            var color = ring==0 ? new Color(1,.8f,.19f) : new Color(.09f,1,.56f);
            color.a = (j<3 ? .48f : .9f)*power;
            return Color.Lerp(color,Color.white,flash);
        }

        // This radius belongs to the light alone. The hit query stays at 6 m.
        internal static float BlastRadius(float t)
        {
            float remaining = 1-t;
            float square = remaining*remaining;
            return 12f - 10.6f*square*square*remaining;
        }

        internal static Vector3 BlastCenter(Vector3 point, float t) =>
            point + Vector3.up*(.16f*(BlastRadius(t)-1.4f)+.85f*Mathf.SmoothStep(0,1,(t-.54f)/.46f));

        // Two closed, independently fading surfaces. Everything is generated
        // in 3D so the terrain can occlude the bottom of a ground impact and
        // the very same geometry reads as a sphere on an airborne target.
        internal sealed class BlastShell
        {
            private const int Sides = 56, Bands = 32;
            private const int Count = (Bands-1)*Sides+2;
            private static readonly Vector3[] normals = Directions();
            internal readonly Vector3[] positions = new Vector3[Count*2];
            internal readonly Color32[] colors = new Color32[Count*2];
            internal readonly int[] triangles = new int[2*6*(Bands-1)*Sides];

            private static Vector3[] Directions()
            {
                var directions = new Vector3[Count];
                directions[0] = Vector3.up;
                directions[Count-1] = Vector3.down;
                for (int row=1; row<Bands; row++)
                {
                    float a = row*Mathf.PI/Bands;
                    for (int col=0; col<Sides; col++)
                        directions[1+(row-1)*Sides+col] = Vector3.up*Mathf.Cos(a)
                            + Radial(Vector3.forward,Vector3.right,Tau*col/Sides)*Mathf.Sin(a);
                }
                return directions;
            }

            internal BlastShell()
            {
                // Single vertices at both poles and a wrapped seam. Submit
                // the translucent outer shell after the hot interior.
                int k=0;
                for (int start=0; start<=Count; start+=Count)
                for (int j=0; j<Sides; j++)
                {
                    int a=start+1+j, b=start+1+(j+1)%Sides;
                    triangles[k++]=start; triangles[k++]=a; triangles[k++]=b;
                    for (int row=1; row<Bands-1; row++,a+=Sides,b+=Sides)
                    {
                        triangles[k++]=a; triangles[k++]=a+Sides; triangles[k++]=b;
                        triangles[k++]=b; triangles[k++]=a+Sides; triangles[k++]=b+Sides;
                    }
                    triangles[k++]=a; triangles[k++]=start+Count-1; triangles[k++]=b;
                }
            }

            private static float Facing(float distanceSquared, float along, float radius) =>
                (along-radius)/Mathf.Sqrt(Mathf.Max(.0001f,distanceSquared+radius*(radius-2*along)));

            internal void Sample(Vector3 point, Vector3 viewer, float t)
            {
                Vector3 center = BlastCenter(point,t);
                float size = BlastRadius(t);
                Vector3 eye = viewer-center;
                float distanceSquared = eye.sqrMagnitude;
                // Don't blind an observer standing inside the blast.
                float outside = Mathf.SmoothStep(0,1,(eye.magnitude-size)/3f);
                float spark = 1-Mathf.SmoothStep(0,1,t/.24f);
                float late = Mathf.SmoothStep(0,1,(t-.39f)/.55f);
                for (int i=0; i<Count; i++)
                {
                    var n = normals[i];
                    // A pair of rising, overlapping waves breaks up the core
                    // and finally burns holes in the shell. No random flicker.
                    float wave = Mathf.Sin(8*n.x+6*n.z-5*t);
                    float fold = Mathf.Sin(13*n.y-15*t+2.4f*wave);
                    float heat = .5f+.27f*fold+.23f*Mathf.Sin(11*n.z-9*n.x+3*n.y+9*t+fold);
                    float core = size*(.79f+.09f*heat-.25f*late);
                    positions[i] = center+n*core;
                    positions[i+Count] = center+n*size;
                    float along = Vector3.Dot(n,eye);
                    float front = Facing(distanceSquared,along,core);
                    float hot = Mathf.Clamp01(.15f+.67f*front+.46f*heat+.58f*spark-.48f*late);
                    var flame = Color.Lerp(new Color(1,.32f,.035f),new Color(1,.98f,.43f),hot);
                    flame = Color.Lerp(flame,new Color(1,1,.93f),Mathf.SmoothStep(0,1,(hot-.78f)/.22f));
                    flame.a = outside*Mathf.SmoothStep(0,1,(front+.04f)*7)*
                        (1-Mathf.SmoothStep(0,1,(t-.27f-.20f*heat)/.28f));
                    colors[i] = flame;

                    front = Facing(distanceSquared,along,size);
                    float edge = 1-Mathf.SmoothStep(0,1,(front-.20f-.19f*heat)/.41f);
                    float rim = 1-Mathf.SmoothStep(0,1,(front-.035f)/.25f);
                    float arc = Mathf.SmoothStep(0,1,(heat-.64f)/.24f);
                    var plasma = Color.Lerp(new Color(1,.86f,.18f),new Color(.025f,1,.37f),edge);
                    plasma = Color.Lerp(plasma,new Color(.76f,1,.82f),Mathf.Max(rim,.73f*arc));
                    float fade = 1-Mathf.SmoothStep(0,1,(t-.37f-.36f*heat)/.27f);
                    plasma.a = outside*Mathf.SmoothStep(0,1,(front+.065f)*10)*fade*
                        Mathf.Clamp01(.16f+.69f*edge+.32f*arc+.18f*rim+.12f*wave);
                    colors[i+Count] = plasma;
                }
            }
        }

        // Two shock fronts and a spray of sparks escape the expanding sphere.
        internal static Color Burst(Vector3[] line, Vector3 center, float t, int j, out float width)
        {
            float expansion = 1-(1-t)*(1-t)*(1-t);
            float fade = 1-Mathf.SmoothStep(0,1,t);
            if (j<5)
            {
                bool core = j<3;
                float flash = 1-Mathf.SmoothStep(0,1,t*5);
                // An immediate flash, followed by a broad ground shock and a
                // second, rising front. Vary their speeds so they split apart.
                float shock = 1-(1-expansion)*(1-expansion);
                float radius = core ? (1.12f+shock*4.1f)*flash
                    : .72f+14.8f*(j==3 ? shock : expansion*.88f);
                var u = j==0 ? Vector3.forward : Vector3.right;
                var v = j<2 ? Vector3.up : Vector3.forward;
                Vector3 origin = j==4 ? center + Vector3.up*(5f*expansion) : center;
                for (int k=0;k<line.Length;k++)
                    line[k] = origin+Radial(u,v,Tau*k/(line.Length-1))*radius;
                width = core ? radius*(1.26f+.16f*j) : (.22f+.79f*(1-t))*fade;
                if (core) return j==0 ? new Color(1,1,.94f,flash) :
                    j==1 ? new Color(1,.82f,.21f,.94f*flash) : new Color(.10f,1,.59f,.64f*flash);
                return j==3 ? new Color(.14f,1,.61f,fade) : new Color(1,.9f,.53f,fade);
            }
            float seed = (17*j%23)/23f;
            float speed = 14.0f+3.2f*seed;
            var ray = Radial(Vector3.right,Vector3.forward,j*2.399963f);
            float vertical = (j*7%13)/8f-.24f;
            Vector3 axis = (ray+Vector3.up*vertical).normalized;
            if (j>=29)
            {
                float light = 1-Mathf.SmoothStep(0,1,t*2.2f);
                float reach = (1+Mathf.SmoothStep(0,1,t*6)*(16+seed*6))*light;
                for (int k=0;k<line.Length;k++)
                    line[k] = center+axis*(reach*k/(line.Length-1));
                width = (.51f+.42f*seed)*light;
                return j%2==0 ? new Color(1,1,.79f,light) : new Color(.48f,1,.76f,light);
            }
            for (int k=0;k<line.Length;k++)
            {
                float s = (float)k/(line.Length-1);
                float p = expansion*(1-s*(.85f-.68f*t));
                line[k] = center + axis*(p*speed)
                    - Vector3.up*(2.3f*t*t*(1-.45f*s));
            }
            width = (.25f+.53f*seed)*fade;
            return j%3==0 ? new Color(.05f,1,.56f,fade)
                : new Color(1,.47f+.51f*seed,.09f+.48f*seed,fade);
        }

        // The visual rig pivots 1.2 local metres above the feet. Its stock
        // motor uses a core position one metre above ground.
        internal static Vector3 SurgePivot(Vector3 center) =>
            center + Vector3.up*(1.2f*Balance.SerpentScale-1f);

        // The reveal starts with a halo behind the jaw. Only after the face
        // shot pulls back does the pressure front sweep ahead of the snout.
        internal static Color Surge(Vector3[] line, Vector3 center, Vector3 axis,
            float t, int j, out float width)
        {
            // Rotate a horizontal basis from downward to the dive heading.
            // Switching cross-product references near vertical would spin the
            // whole aura as a moving enemy passes underneath.
            Vector3 u = axis.y > .999f ? Vector3.Cross(Vector3.forward,axis).normalized :
                Vector3.right + (Vector3.up-axis)*(axis.x/(1-axis.y));
            Vector3 v = Vector3.Cross(axis,u);
            float elapsed = t*SurgeDuration;
            const float release = Balance.AscentDive-SurgeStart;
            float rush = Mathf.SmoothStep(0,1,(elapsed-release+.28f)/.32f);
            float power = Mathf.SmoothStep(0,1,elapsed/.29f)*
                Mathf.SmoothStep(0,1,(SurgeDuration-elapsed)/.09f);
            center = SurgePivot(center);
            if (j<3)
            {
                // Each ring peels off from the nose, runs over the shoulders
                // and vanishes at the tip of the tail before restarting.
                float run = Mathf.Repeat(1.28f*elapsed+2.4f*Mathf.Max(0,elapsed-release)+j/3f,1);
                float radius = 1.75f + .95f*run - rush*(1.25f-1.25f*Mathf.Sqrt(run));
                var origin = center+axis*(1.2f+4.1f*rush-9.2f*run);
                for(int k=0;k<line.Length;k++)
                    line[k] = origin+Radial(u,v,Tau*k/(line.Length-1))*radius;
                float pulse = power*Mathf.Max(0,Mathf.Sin(Mathf.PI*run));
                width = (.10f+.17f*rush)*pulse;
                return new Color(.48f,1,.56f,pulse*(.46f+.46f*rush));
            }

            // Eight translucent emerald ribbons give the sheath volume.
            // Narrow, brighter edges travel backwards along its surface.
            bool edge = j>=11;
            int lane = (j-3)%8;
            float seed = (lane*5%8)/8f;
            float angle = Tau*(lane+(edge ? .33f : 0))/8;
            float nose = 1.6f+3.9f*rush;
            float span = 8.7f+seed*1.6f+rush*(3.4f+seed*1.1f);
            for(int k=0;k<line.Length;k++)
            {
                float s = (float)k/(line.Length-1);
                float flow = 13f*s-12f*elapsed-15f*Mathf.Max(0,elapsed-release)+lane;
                float ripple = Mathf.Sin(flow);
                float r = Mathf.Lerp(1.65f+.45f*s, .14f+1.71f*Mathf.Sin(Mathf.PI*Mathf.Sqrt(s))+.21f*s,rush)
                    + s*(.18f*ripple+.28f*seed) + (edge ? .22f : 0);
                float a = angle + (.45f+.19f*seed)*s + .10f*ripple;
                line[k] = center + axis*(nose-span*s) + Radial(u,v,a)*r;
            }
            // Opposing sides overlap on the follow shot. Let the markings
            // read through those layers even under additive blending.
            width = power*(edge ? .10f+.10f*rush : .90f+.36f*rush);
            if (edge) return new Color(.08f+.55f*seed,1,.24f+.21f*seed,power*(.55f+.20f*rush));
            return new Color(.015f,1,.18f+.12f*seed,power*(.22f+.03f*rush));
        }
    }
}

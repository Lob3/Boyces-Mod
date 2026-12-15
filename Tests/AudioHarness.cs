using System;
using System.Collections.Generic;
using System.Reflection;
using RoR2;
using UnityEngine;

namespace UnityEngine
{
    public class Object
    {
        public bool destroyed;
        public static implicit operator bool(Object value) => value != null && !value.destroyed;
    }

    public class MonoBehaviour : Object { }
    public class GameObject : Object
    {
        public T AddComponent<T>() where T : MonoBehaviour, new()
        {
            var component = new T();
            Invoke(component, "Awake");
            return component;
        }
        public static void Invoke(MonoBehaviour target, string message) =>
            target.GetType().GetMethod(message, BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.Instance).Invoke(target, null);
    }

    public enum RuntimePlatform { WindowsPlayer, LinuxPlayer }
    public static class Application
    {
        public static RuntimePlatform platform = RuntimePlatform.WindowsPlayer;
        public static bool isBatchMode = false, isFocused = true;
    }
    public static class Time
    {
        public static float time, unscaledTime, timeScale = 1;
    }
    public static class Debug
    {
        public static void LogWarning(object message) => System.Console.WriteLine(message);
    }
    public struct Vector3
    {
        public float x, y, z;
        public static Vector3 operator -(Vector3 a,Vector3 b) =>
            new Vector3 { x=a.x-b.x, y=a.y-b.y, z=a.z-b.z };
        public float sqrMagnitude => x*x+y*y+z*z;
    }
    public class Transform { public Vector3 position; }
    public class Camera : Object { public Transform transform = new Transform(); }
}

namespace RoR2
{
    public class CharacterBody : UnityEngine.Object { public Vector3 corePosition; }
    public class CameraRigController : UnityEngine.Object
    {
        public static readonly List<CameraRigController> readOnlyInstancesList = new List<CameraRigController>();
        public bool isActiveAndEnabled = true;
        public CharacterBody targetBody;
        public Camera sceneCam = new Camera();
    }
    public class PauseStopController : UnityEngine.Object
    {
        public static PauseStopController instance = new PauseStopController();
        public bool isPaused;
    }
    public class Console : UnityEngine.Object
    {
        public class ConVar
        {
            public string value;
            public string GetString() => value;
        }
        public static Console instance = new Console();
        private readonly Dictionary<string,ConVar> settings = new Dictionary<string,ConVar>
        {
            ["volume_master"] = new ConVar { value="100" },
            ["volume_sfx"] = new ConVar { value="100" },
            ["audio_focused_only"] = new ConVar { value="1" }
        };
        public ConVar FindConVar(string name) => settings[name];
    }
}

namespace SkyTrio
{
    // Simulate the transport's five reusable 10 ms buffers. Each tick consumes
    // one queued block. The samples are copied before the next render callback.
    internal sealed class WaveOutput : IDisposable
    {
        internal const int Rate=48000, Frames=480;
        internal static WaveOutput last;
        internal static bool available = true;
        internal static int attempts, active;
        private readonly Queue<short[]> queue = new Queue<short[]>();
        private readonly short[] block = new short[Frames * 2];
        private bool disposed;
        internal bool IsOpen { get; private set; }
        internal int QueuedFrames => queue.Count * Frames;
        internal bool Open()
        {
            attempts++;
            if (!available || disposed) return false;
            if (!IsOpen) active++;
            IsOpen = true;
            last = this;
            return true;
        }
        internal void Pump(Action<short[]> render)
        {
            if (!IsOpen) return;
            int free = 5 - queue.Count;
            for (int i=0; i<free; i++)
            {
                Array.Clear(block,0,block.Length);
                render(block);
                queue.Enqueue((short[])block.Clone());
            }
        }
        internal static short[] Take() => last != null && last.queue.Count != 0
            ? last.queue.Dequeue() : new short[Frames*2];
        internal void Flush() => queue.Clear();
        public void Dispose()
        {
            if (IsOpen) active--;
            disposed = true;
            IsOpen = false;
            Flush();
        }
    }

    internal static class AudioHarness
    {
        private static CharacterBody body;
        private static RayMixer mixer;
        private static int checks;
        private static void Check(bool result,string message)
        {
            if (!result) throw new Exception(message);
            checks++;
        }
        private static void Start(bool batch=false)
        {
            Time.time = Time.unscaledTime = 0;
            Time.timeScale = 1;
            Application.isFocused = true;
            Application.isBatchMode = batch;
            RoR2.Console.instance = new RoR2.Console();
            PauseStopController.instance.isPaused = false;
            CameraRigController.readOnlyInstancesList.Clear();
            body = new CharacterBody();
            CameraRigController.readOnlyInstancesList.Add(new CameraRigController { targetBody=body });
            WaveOutput.attempts = 0;
            WaveOutput.available = true;
            WaveOutput.last = null;
            mixer = new GameObject().AddComponent<RayMixer>();
        }
        private static void Destroy()
        {
            GameObject.Invoke(mixer,"OnDestroy");
            Check(!RayMixer.Instance && WaveOutput.active==0, "Mixer or device survived OnDestroy");
            Check(WaveOutput.last==null || WaveOutput.last.QueuedFrames==0, "PCM survived OnDestroy");
        }
        private static RayAudio Play(RayAudio.Cue cue=RayAudio.Cue.Ascent, float elapsed=0)
        {
            var v = RayAudio.Play(cue,body,elapsed);
            Check(v!=null, "Could not play "+cue);
            return v;
        }
        private static void Set(string key,string value) =>
            RoR2.Console.instance.FindConVar(key).value = value;
        private static short[] Tick(int count=1)
        {
            short[] block = null;
            for (int i=0;i<count;i++)
            {
                GameObject.Invoke(mixer,"LateUpdate");
                block = WaveOutput.Take();
                Time.unscaledTime += .01f;
                Time.time += Time.timeScale*.01f;
            }
            return block;
        }
        private static bool Silent(short[] block) => Array.TrueForAll(block,s=>s==0);

        // Read the source independently of the mixer. Compare interleaved PCM
        // at the requested timeline position, including the two cue overlap.
        private static void Expect(short[] block, float seconds, RayAudio.Cue cue,
            float gain=.5f, RayAudio.Cue? other=null)
        {
            var mix = new float[block.Length];
            foreach (var clip in new RayAudio.Cue?[]{cue,other})
            {
                if (!clip.HasValue) continue;
                using (var stream=typeof(AudioHarness).Assembly.GetManifestResourceStream(clip+".wav"))
                using (var reader=new System.IO.BinaryReader(stream))
                {
                    stream.Position = 44 + 4*(int)(seconds*WaveOutput.Rate);
                    for (int i=0;i<mix.Length;i++) mix[i] += reader.ReadInt16()*gain;
                }
            }
            Check(!Silent(block),"Unexpected silence for "+cue);
            for (int i=0;i<block.Length;i++)
            {
                int expected = (int)Math.Min(32767f,Math.Max(-32768f,mix[i]));
                if (Math.Abs(expected-block[i])>1)
                    throw new Exception($"{cue} at {seconds}s sample {i}: expected {expected}, got {block[i]}");
            }
            checks++;
        }

        private static void Clips()
        {
            foreach (RayAudio.Cue cue in Enum.GetValues(typeof(RayAudio.Cue)))
            {
                Start();
                Play(cue,.5f);
                Expect(Tick(),.5f,cue);
                Expect(Tick(),.51f,cue);
                Destroy();
            }
            Start();
            foreach (float age in new[]{-1f,float.NaN,float.PositiveInfinity,90f})
                Check(RayAudio.Play(RayAudio.Cue.Ascent,body,age)==null,"Invalid seek accepted");
            Check(WaveOutput.attempts==0,"Invalid seek opened the driver");
            Destroy();
        }

        private static void Settings()
        {
            foreach (var key in new[]{"volume_master","volume_sfx"})
            {
                Start();
                Play();
                Check(!Silent(Tick(8)), "Initial output");
                Set(key,"0");
                Check(Silent(Tick(16)) && WaveOutput.last.QueuedFrames==0, key+" did not mute and flush");
                Set(key,"100");
                Check(!Silent(Tick(16)),key+" did not resume");
                Destroy();
            }
            Start();
            Set("volume_master","50");
            Set("volume_sfx","50");
            Play(RayAudio.Cue.Ascent,.5f);
            Expect(Tick(),.5f,RayAudio.Cue.Ascent,.25f);
            Destroy();

            Start();
            Play();
            Tick(10);
            Application.isFocused = false;
            Check(Silent(Tick()) && WaveOutput.last.QueuedFrames==0,"Background playback while muted");
            Tick(35);
            Application.isFocused = true;
            float position = Time.time;
            Expect(Tick(),position,RayAudio.Cue.Ascent);
            Set("audio_focused_only","0");
            Application.isFocused = false;
            Check(!Silent(Tick(20)), "Background playback disabled despite opting in");
            Destroy();

            Start();
            Set("volume_sfx","0");
            for(int i=0;i<8;i++) Play(RayAudio.Cue.Meteor);
            Check(Silent(Tick(160)), "Silent voices produced output");
            Set("volume_sfx","100");
            Play();
            Check(!Silent(Tick(8)), "Expired muted cues occupied voice slots");
            Destroy();
        }

        private static void PauseAndStop()
        {
            Start();
            var v = Play();
            Tick(20);
            Time.timeScale = 0;
            Check(Silent(Tick()) && WaveOutput.last.QueuedFrames==0,"Pause did not flush");
            Tick(20);
            Time.timeScale = 1;
            float position = Time.time;
            Expect(Tick(),position,RayAudio.Cue.Ascent);
            PauseStopController.instance.isPaused = true;
            Check(Silent(Tick()) && WaveOutput.last.QueuedFrames==0,"Network pause did not flush");
            PauseStopController.instance.isPaused = false;
            Check(!Silent(Tick()), "Network resume failed");
            v.Stop();
            v.Stop();
            Check(Silent(Tick()), "Stopped voice survived");
            Destroy();

            Start();
            var a = Play(RayAudio.Cue.Ascent,.5f);
            var b = Play(RayAudio.Cue.Blast,.5f);
            Expect(Tick(),.5f,RayAudio.Cue.Ascent,.5f,RayAudio.Cue.Blast);
            a.Stop();
            Tick(9);
            Expect(Tick(),.60f,RayAudio.Cue.Blast);
            Check(WaveOutput.attempts==1 && WaveOutput.active==1, "Multiple devices for simultaneous sounds");
            b.Stop();
            Check(WaveOutput.last.QueuedFrames==0 && Silent(Tick()), "Last voice did not flush queued audio");
            Destroy();
            b.Stop();
            Check(RayAudio.Play(RayAudio.Cue.Ascent,body)==null,"Started after mixer destruction");
        }

        private static void Fallback()
        {
            Start(true);
            Check(RayAudio.Play(RayAudio.Cue.Ascent,body)==null && WaveOutput.attempts==0, "Opened in batch mode");
            Destroy();
            Start();
            WaveOutput.available = false;
            Check(RayAudio.Play(RayAudio.Cue.Ascent,body)==null && WaveOutput.attempts==1, "Missing device fallback");
            WaveOutput.available = true;
            Check(RayAudio.Play(RayAudio.Cue.Ascent,body)==null && WaveOutput.attempts==1, "Missing retry cooldown");
            Time.unscaledTime += 2.1f;
            Play();
            Check(!Silent(Tick(6)), "Did not recover after output device returned");
            Destroy();
        }

        private static void Lifetime()
        {
            Start();
            Play(RayAudio.Cue.Meteor);
            Tick(10);
            var first = WaveOutput.last;
            Check(Silent(Tick(145)) && first.IsOpen,"Natural cue end or warm interval");
            var second = Play(RayAudio.Cue.Meteor);
            Check(!Silent(Tick(5)) && WaveOutput.attempts==1,"Warm device not reused");
            second.Stop();
            Tick(110);
            Check(!first.IsOpen && WaveOutput.active==0, "Device open after a second idle");
            Play();
            Check(!Silent(Tick(6)) && WaveOutput.last!=first && WaveOutput.attempts==2,
                "Failed to start on a fresh device");
            body.destroyed = true;
            Check(Silent(Tick(8)),"Destroyed body continued playing");
            Destroy();

            Start();
            var view=CameraRigController.readOnlyInstancesList[0];
            view.targetBody=new CharacterBody();
            body.corePosition=new Vector3 { x=30 };
            Play(RayAudio.Cue.Ascent,.5f);
            Expect(Tick(),.5f,RayAudio.Cue.Ascent,.12f);
            Destroy();
        }

        private static void Warmup()
        {
            Start();
            var teammate = new CharacterBody();
            mixer.Register(body);
            mixer.Register(teammate);
            Check(WaveOutput.attempts==1 && WaveOutput.active==1 && Silent(Tick(140)),
                "Spawn should warm one silent device for both players");
            mixer.Unregister(teammate);
            Tick(140);
            var first = Play(RayAudio.Cue.Meteor,.19f);
            Check(!Silent(Tick()) && WaveOutput.attempts==1, "First cast reopened the device");
            first.Stop();
            Tick(160);
            Check(WaveOutput.active==1, "Released the remaining caster's device");
            mixer.Unregister(body);
            Tick(120);
            Check(WaveOutput.active==0, "Last caster left device open");
            Destroy();
        }

        public static int Main()
        {
            try
            {
                Clips();
                PauseAndStop();
                Fallback();
                Settings();
                Lifetime();
                Warmup();
                System.Console.WriteLine($"Passed {checks} audio checks with all four embedded WAVs and a silent PCM sink.");
                return 0;
            }
            catch(Exception e) { System.Console.Error.WriteLine(e); return 1; }
        }
    }
}

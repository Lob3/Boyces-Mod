using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using RoR2;
using UnityEngine;

namespace SkyTrio
{
    // One handle per skill state. The blast has its own handle because
    // contact is decided during the dive, never at the start of the shot.
    internal sealed class RayAudio
    {
        internal enum Cue { Ascent, Blast, Evolution, Meteor }
        internal readonly Cue kind;
        internal readonly CharacterBody body;
        internal readonly short[] pcm;
        internal readonly float start;
        internal int frame;
        internal float level;

        internal RayAudio(Cue cue, CharacterBody owner, short[] data, float elapsed)
        {
            kind = cue;
            body = owner;
            pcm = data;
            start = Time.time - elapsed;
            frame = (int)(elapsed * WaveOutput.Rate);
        }

        internal static RayAudio Play(Cue cue, CharacterBody body, float elapsed = 0f)
        {
            var mixer = RayMixer.Instance;
            return mixer && body ? mixer.Begin(cue, body, elapsed) : null;
        }

        internal void Stop()
        {
            var mixer = RayMixer.Instance;
            if (mixer) mixer.End(this);
        }
    }

    // RoR2 disables the Unity AudioManager. Mix the embedded sound effects
    // once per client, on Unity's main thread, without loading a Wwise bank.
    internal sealed class RayMixer : MonoBehaviour
    {
        internal static RayMixer Instance { get; private set; }
        private WaveOutput output = new WaveOutput();
        private readonly List<RayAudio> playing = new List<RayAudio>(8);
        private readonly short[][] clips = new short[4][];
        private readonly float[] scratch = new float[WaveOutput.Frames * 2];
        private Action<short[]> render;
        private float gain, refresh, retry, releaseAt;
        private bool focusedOnly, suspended;
        private readonly HashSet<CharacterBody> casters = new HashSet<CharacterBody>();

        private void Awake()
        {
            if (Application.isBatchMode || Application.platform != RuntimePlatform.WindowsPlayer) return;
            Instance = this;
            render = Mix;
        }

        // The first waveOutOpen can take well over a frame. Pay that cost
        // during spawning, keeping a single device for all live Rayquazas.
        internal void Register(CharacterBody owner)
        {
            if (!owner || !casters.Add(owner) || Time.unscaledTime < retry) return;
            try
            {
                for (int i=0; i<clips.Length; i++)
                    if (clips[i] == null) clips[i] = ReadClip((RayAudio.Cue)i);
                if (!output.IsOpen && !output.Open()) retry = Time.unscaledTime + 2f;
            }
            catch (Exception e) { Fail(e); }
        }

        internal void Unregister(CharacterBody owner)
        {
            if (casters.Remove(owner) && casters.Count == 0) releaseAt = Time.unscaledTime+1f;
        }

        private static short[] ReadClip(RayAudio.Cue cue)
        {
            // The package verifier restricts our inputs to canonical 44-byte
            // PCM headers with interleaved 48 kHz, 16-bit stereo samples.
            using (var stream = typeof(RayMixer).Assembly.GetManifestResourceStream(cue + ".wav"))
            using (var r = new BinaryReader(stream))
            {
                if (r.ReadInt32() != 0x46464952 || r.ReadUInt32() != stream.Length-8 ||
                    r.ReadInt32() != 0x45564157 || r.ReadInt32() != 0x20746d66 ||
                    r.ReadInt32() != 16 || r.ReadInt16() != 1 || r.ReadInt16() != 2 ||
                    r.ReadInt32() != WaveOutput.Rate || r.ReadInt32() != WaveOutput.Rate*4 ||
                    r.ReadInt16() != 4 || r.ReadInt16() != 16 || r.ReadInt32() != 0x61746164)
                    throw new InvalidDataException(cue.ToString());
                int count = r.ReadInt32();
                if (count < 4 || count % 4 != 0 || count != stream.Length-44)
                    throw new InvalidDataException(cue.ToString());
                var samples = new short[count/2];
                Buffer.BlockCopy(r.ReadBytes(count),0,samples,0,count);
                return samples;
            }
        }

        private static float Volume(string name)
        {
            string raw = RoR2.Console.instance.FindConVar(name)?.GetString();
            if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                float.IsNaN(value)) throw new InvalidOperationException(name);
            return (float)Math.Sin(Math.Max(0,Math.Min(100,value)) * (Math.PI/200));
        }

        private void Settings()
        {
            gain = .50f * Volume("volume_master") * Volume("volume_sfx");
            focusedOnly = RoR2.Console.instance.FindConVar("audio_focused_only")?.GetString() != "0";
            refresh = Time.unscaledTime + .10f;
        }

        internal RayAudio Begin(RayAudio.Cue cue, CharacterBody body, float elapsed)
        {
            if (playing.Count >= 8 || Time.unscaledTime < retry || !RoR2.Console.instance ||
                elapsed < 0 || float.IsNaN(elapsed) || float.IsInfinity(elapsed)) return null;
            try
            {
                Settings();
                var samples = clips[(int)cue] ?? (clips[(int)cue] = ReadClip(cue));
                if (elapsed * WaveOutput.Rate >= samples.Length/2) return null;
                if (!output.IsOpen && !output.Open())
                {
                    retry = Time.unscaledTime + 2f;
                    return null;
                }
                var voice = new RayAudio(cue,body,samples,elapsed);
                playing.Add(voice);
                return voice;
            }
            catch (Exception e)
            {
                Fail(e);
                return null; // State can use the built-in event.
            }
        }

        internal void End(RayAudio voice)
        {
            if (playing.Remove(voice) && playing.Count == 0 && output.QueuedFrames > 0) output.Flush();
        }

        private static float Level(RayAudio voice)
        {
            if (voice.kind == RayAudio.Cue.Evolution) return 1f; // Shared shot.
            float level = 0;
            foreach (var view in CameraRigController.readOnlyInstancesList)
            {
                if (!view || !view.isActiveAndEnabled) continue;
                if (view.targetBody == voice.body) return 1f;
                if (!view.sceneCam) continue;
                float d2 = (view.sceneCam.transform.position - voice.body.corePosition).sqrMagnitude;
                level = Math.Max(level,.48f / (1f + d2/900f));
            }
            return level;
        }

        private void LateUpdate()
        {
            if (playing.Count == 0 && (casters.Count > 0 || !output.IsOpen)) return;
            try
            {
                for (int i = playing.Count-1; i >= 0; --i)
                {
                    var v = playing[i];
                    if (!v.body || (Time.time-v.start)*WaveOutput.Rate >= v.pcm.Length/2)
                        playing.RemoveAt(i);
                }
                if (playing.Count == 0)
                {
                    // Keep the device warm between rapid Meteor casts, then
                    // release it so the next scene picks up device changes.
                    if (Time.unscaledTime >= releaseAt)
                    {
                        output.Dispose();
                        output = new WaveOutput();
                        suspended = false;
                    }
                    return;
                }
                releaseAt = Time.unscaledTime + 1f;
                if (Time.unscaledTime >= refresh) Settings();
                bool pause = Time.timeScale <= 0f || (PauseStopController.instance && PauseStopController.instance.isPaused);
                if (pause || gain <= 0 || (focusedOnly && !Application.isFocused))
                {
                    if (!suspended) output.Flush();
                    suspended = true;
                    return;
                }

                // Maintain contiguous audio through normal frame jitter.
                // Seek after pause, a focus change or a long frame stall.
                int lead = output.QueuedFrames;
                bool needed = false;
                foreach (var v in playing)
                {
                    float age = Math.Max(0f,Time.time-v.start);
                    int expected = (int)(age * WaveOutput.Rate) + lead;
                    if (suspended || Math.Abs(expected-v.frame) > WaveOutput.Rate * .070f)
                        v.frame = expected;
                    v.level = gain * Level(v);
                    needed |= v.frame < v.pcm.Length/2;
                }
                suspended = false;
                if (needed) output.Pump(render);
                if (!output.IsOpen) playing.Clear();
            }
            catch (Exception e) { Fail(e); }
        }

        private void Mix(short[] block)
        {
            Array.Clear(scratch,0,scratch.Length);
            foreach (var v in playing)
            {
                int offset = v.frame*2;
                int count = Math.Min(block.Length,v.pcm.Length-offset);
                for (int i=0; i<count; i++) scratch[i] += v.pcm[offset+i]*v.level;
                v.frame += WaveOutput.Frames;
            }
            for (int i=0; i<block.Length; i++)
                block[i] = (short)Math.Min(32767f,Math.Max(-32768f,scratch[i]));
        }

        private void Fail(Exception e)
        {
            playing.Clear();
            retry = Time.unscaledTime + 10f;
            if (output.IsOpen) output.Flush();
            Debug.LogWarning("[Boyce's Mod] Using game audio after playback error: " + e.Message);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            casters.Clear();
            playing.Clear();
            output.Dispose();
        }
    }
}

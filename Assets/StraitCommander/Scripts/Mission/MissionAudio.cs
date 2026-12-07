using System.Collections.Generic;
using UnityEngine;
using StraitCommander.Bus;
using StraitCommander.Mission.Core;

namespace StraitCommander.Mission
{
    /// <summary>
    /// All sound of the intercept mission:
    /// - player engine: idle and fast loops cross-faded by throttle/speed (equal power), pitch follows rpm
    /// - sea ambience: calm and storm loops mixed by Wave Height
    /// - target and civilian engines: 3D sound that fades with distance
    /// - loudhailer on F, VHF cue at mission start (through the EventBus)
    /// </summary>
    public class MissionAudio : MonoBehaviour
    {
        PatrolBoat patrol; TargetBoat target; float waveHeight;
        AudioSource pIdle, pFast, wCalm, wStorm, tIdle, tFast;
        float rpm, tRpm, tPitch = 1f;
        bool revealed;
        const float EngineVol = 0.7f, WaveVol = 0.9f, TargetVol = 0.9f, CivVol = 0.45f;

        void OnEnable() { EventBus.Subscribe<LoudhailerFired>(OnLoudhailer); EventBus.Subscribe<MissionStarted>(OnStarted); EventBus.Subscribe<SuspectConfirmed>(OnReveal); }
        void OnDisable() { EventBus.Unsubscribe<LoudhailerFired>(OnLoudhailer); EventBus.Unsubscribe<MissionStarted>(OnStarted); EventBus.Unsubscribe<SuspectConfirmed>(OnReveal); }
        void OnReveal(SuspectConfirmed e) { revealed = true; }
        void OnLoudhailer(LoudhailerFired e) { AudioBank.Play2D("loudhailer", 0.9f); }
        void OnStarted(MissionStarted e) { AudioBank.Play2D("vhf_warning", 0.75f, 1.0f); }

        static AudioSource Make(GameObject go, string clipName, float vol, bool spatial)
        {
            var clip = AudioBank.Get(clipName); if (clip == null) return null;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.playOnAwake = false; s.volume = vol; s.spatialBlend = spatial ? 1f : 0f;
            if (spatial)
            {
                s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 40f; s.maxDistance = 1500f; s.dopplerLevel = 0.3f;
            }
            s.time = Random.value * clip.length * 0.98f;   // different phase for every boat
            s.Play();
            return s;
        }

        public void Begin(PatrolBoat p, TargetBoat t, List<CivilianBoat> civs, float waveHeight01)
        {
            patrol = p; target = t; waveHeight = Mathf.Clamp01(waveHeight01);
            pIdle = Make(gameObject, "engine_idle", 0f, false);
            pFast = Make(gameObject, "engine_fast", 0f, false);
            wCalm = Make(gameObject, "waves_calm", 0f, false);
            wStorm = Make(gameObject, "waves_storm", 0f, false);
            tIdle = Make(t.gameObject, "engine_idle", 0f, true);
            tFast = Make(t.gameObject, "engine_fast", 0f, true);
            tPitch = Mathf.Lerp(0.65f, 1f, Mathf.InverseLerp(10f, 40f, t.maxSpeed));   // heavy slow boats sound lower
            foreach (var c in civs)
            {
                var s = Make(c.gameObject, "engine_idle", CivVol, true);
                if (s != null) s.pitch = c.radius > 12f ? 0.55f : (c.radius > 6f ? 0.75f : 0.95f) * Random.Range(0.92f, 1.08f);
            }
        }

        static void Mix(AudioSource idle, AudioSource fast, float r, float vol, float pitchScale)
        {
            if (idle != null) { idle.volume = vol * Mathf.Cos(r * 1.5708f); idle.pitch = pitchScale * (0.9f + 0.3f * r); }
            if (fast != null) { fast.volume = vol * Mathf.Sin(r * 1.5708f); fast.pitch = pitchScale * (0.85f + 0.3f * r); }
        }

        void Update()
        {
            if (patrol == null || target == null) return;
            if (PlayerInputReader.MutePressed()) AudioListener.volume = AudioListener.volume > 0.01f ? 0f : 1f;
            float dt = Time.deltaTime;

            float want = Mathf.Max(Mathf.Clamp01(Mathf.Abs(patrol.Lever)), Mathf.Clamp01(Mathf.Abs(patrol.Speed) / Mathf.Max(1f, patrol.maxSpeed)));
            rpm = Mathf.MoveTowards(rpm, want, 0.9f * dt);                  // the engine spools up and down, it does not jump
            Mix(pIdle, pFast, rpm, EngineVol, 1f);

            float storm = Mathf.Clamp01(waveHeight * 1.2f);
            if (wCalm != null) wCalm.volume = WaveVol * Mathf.Cos(storm * 1.5708f);
            if (wStorm != null) wStorm.volume = WaveVol * Mathf.Sin(storm * 1.5708f);

            bool gone = target.Brain.State == TargetState.Escaped;
            float tWant = revealed ? Mathf.Clamp01(target.Speed / Mathf.Max(1f, target.maxSpeed)) : 0f;   // sounds like ordinary traffic until identified
            tRpm = Mathf.MoveTowards(tRpm, tWant, 1.2f * dt);
            Mix(tIdle, tFast, tRpm, gone ? 0f : (revealed ? TargetVol : CivVol), tPitch);
        }
    }
}

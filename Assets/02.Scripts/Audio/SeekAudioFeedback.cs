using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using SHIC.Core;

namespace SHIC.Audio
{
    public enum SeekCue { Tap, Ready, Cancel, Countdown, Start, Morph, Shot, Capture, Win, Lose, Step, Ambient }

    /// <summary>Small procedural prototype cues; no external audio files or gameplay RPCs.</summary>
    public class SeekAudioFeedback : MonoBehaviour
    {
        private static SeekAudioFeedback instance;
        private static bool quitting;
        private readonly Dictionary<SeekCue, AudioClip> clips = new Dictionary<SeekCue, AudioClip>();
        private AudioSource ui, ambient;
        private AudioListener fallback;
        private NetworkHuntRound round;
        private NetworkHuntPlayer local;
        private HuntPhase phase = HuntPhase.Lobby;
        private bool ready;
        private int countdown = -1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; quitting = false; }
        private static NetworkHuntPlayer Local
        {
            get
            {
                var manager = NetworkManager.Singleton;
                return manager != null && manager.IsConnectedClient && manager.LocalClient?.PlayerObject != null
                    ? manager.LocalClient.PlayerObject.GetComponent<NetworkHuntPlayer>() : null;
            }
        }
        private static SeekAudioFeedback Ensure()
        {
            if (instance == null && !quitting) new GameObject("SEEK Audio", typeof(SeekAudioFeedback));
            return instance;
        }
        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this; DontDestroyOnLoad(gameObject);
            ui = gameObject.AddComponent<AudioSource>(); ui.playOnAwake = false; ui.spatialBlend = 0; ui.volume = .45f;
            ambient = gameObject.AddComponent<AudioSource>(); ambient.playOnAwake = false; ambient.loop = true; ambient.volume = .025f;
            fallback = gameObject.AddComponent<AudioListener>(); fallback.enabled = false;
        }
        public static void Play(SeekCue cue, float gain = 1)
        {
            var audio = Ensure();
            if (audio != null && SHIC.UI.SeekPreferences.Effects) audio.ui.PlayOneShot(audio.Clip(cue), gain);
        }
        public static void PlayWorld(SeekCue cue, AudioSource source, float gain)
        {
            var player = Local; var current = NetworkHuntRound.Instance;
            if (!SHIC.UI.SeekPreferences.Effects || player == null || current == null || !current.IsSpawned ||
                (player.Seeker.Value && current.Phase.Value == HuntPhase.Ready)) return;
            var audio = Ensure(); if (audio != null && source != null) source.PlayOneShot(audio.Clip(cue), gain);
        }
        private void LateUpdate()
        {
            var player = Local;
            fallback.enabled = player == null || !player.HasActiveAudioListener;
            if (local != player) { local = player; ready = player != null && player.Ready.Value; }
            else if (player != null && ready != player.Ready.Value)
            { ready = player.Ready.Value; Play(ready ? SeekCue.Ready : SeekCue.Cancel, .7f); }
            var current = NetworkHuntRound.Instance;
            if (round != current) { round = current; phase = HuntPhase.Lobby; countdown = -1; }
            if (current != null && current.IsSpawned && current.Phase.Value != phase)
            {
                phase = current.Phase.Value;
                if (phase == HuntPhase.Ready) Play(SeekCue.Ready);
                else if (phase == HuntPhase.Hunting) Play(SeekCue.Start);
                else if (phase == HuntPhase.SeekerWin || phase == HuntPhase.HidersWin)
                {
                    bool won = player != null && ((phase == HuntPhase.SeekerWin) == player.Seeker.Value);
                    Play(won ? SeekCue.Win : SeekCue.Lose);
                }
            }
            if (current != null && current.IsSpawned && phase == HuntPhase.Ready)
            {
                int seconds = Mathf.CeilToInt(current.TimeLeft.Value);
                if (seconds != countdown && seconds > 0 && seconds <= 3) Play(SeekCue.Countdown, .6f);
                countdown = seconds;
            }
            bool hum = current != null && current.IsSpawned && phase == HuntPhase.Hunting && player != null && !player.Captured.Value;
            if (hum && !ambient.isPlaying) { ambient.clip = Clip(SeekCue.Ambient); ambient.Play(); }
            if (!hum && ambient.isPlaying) ambient.Stop();
        }
        private AudioClip Clip(SeekCue cue)
        {
            if (clips.TryGetValue(cue, out var clip)) return clip;
            const int rate = 22050;
            float duration = cue == SeekCue.Ambient ? 2 : cue == SeekCue.Step ? .11f : cue == SeekCue.Tap ? .045f :
                cue == SeekCue.Countdown ? .12f : cue == SeekCue.Shot ? .16f : cue == SeekCue.Win ? .8f : .36f;
            float frequency = cue == SeekCue.Shot ? 190 : cue == SeekCue.Capture ? 520 : cue == SeekCue.Step ? 85 :
                cue == SeekCue.Countdown ? 880 : cue == SeekCue.Morph ? 260 : cue == SeekCue.Start ? 440 : 650;
            var data = new float[Mathf.CeilToInt(duration * rate)];
            uint noise = 173;
            float filteredNoise = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / rate, progress = t / duration;
                noise = unchecked(noise * 1664525 + 1013904223);
                float random = ((noise >> 8) / 16777215f) * 2 - 1;
                filteredNoise += (random - filteredNoise) * .15f;
                float tone;
                if (cue == SeekCue.Ambient) tone = .22f * Mathf.Sin(2 * Mathf.PI * 110 * t) + .02f * random;
                else
                {
                    float sweep = cue == SeekCue.Lose || cue == SeekCue.Cancel || cue == SeekCue.Capture ? -330 : 430;
                    float angle = 2 * Mathf.PI * (frequency * t + sweep * t * t * .5f);
                    tone = Mathf.Sin(angle) * .3f;
                    if (cue == SeekCue.Shot) tone = tone * .4f + random * .35f;
                    if (cue == SeekCue.Step) tone += filteredNoise * .3f;
                    if (cue == SeekCue.Win)
                    {
                        float note = progress < .25f ? 523 : progress < .5f ? 659 : progress < .75f ? 784 : 1047;
                        tone = Mathf.Sin(2 * Mathf.PI * note * t) * .3f * Mathf.Min(1, (progress * 4 % 1) * 15);
                    }
                }
                float envelope = cue == SeekCue.Ambient ? Mathf.Min(1, Mathf.Min(t, duration - t) * 40) :
                    Mathf.Min(1, t * 200) * Mathf.Pow(1 - progress, 2);
                data[i] = tone * envelope;
            }
            clip = AudioClip.Create("SEEK " + cue, data.Length, 1, rate, false); clip.SetData(data, 0);
            clips.Add(cue, clip); return clip;
        }
        private void OnApplicationQuit() { quitting = true; }
        private void OnDestroy()
        {
            if (instance != this) return;
            instance = null; foreach (var clip in clips.Values) if (clip != null) Destroy(clip);
        }
    }
}

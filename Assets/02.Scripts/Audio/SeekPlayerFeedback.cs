using UnityEngine;
using System.Linq;
using SHIC.Core;

namespace SHIC.Audio
{
    /// <summary>Plays observed state transitions once, with positional footsteps for nearby players.</summary>
    public class SeekPlayerFeedback : MonoBehaviour
    {
        private NetworkHuntPlayer player;
        private AudioSource source;
        private Vector3 position;
        private int prop;
        private float shot, distance, nextStep;
        private bool captured;
        private void Start()
        {
            player = GetComponent<NetworkHuntPlayer>();
            source = gameObject.AddComponent<AudioSource>(); source.playOnAwake = false;
            source.spatialBlend = 1; source.dopplerLevel = 0; source.minDistance = 1.5f; source.maxDistance = 18;
            source.rolloffMode = AudioRolloffMode.Linear;
            position = transform.position; prop = player.PropId.Value; captured = player.Captured.Value; shot = player.ShotCooldown.Value;
            player.LocalShotRequested += LocalShot;
        }
        private void LocalShot() { SeekAudioFeedback.Play(SeekCue.Shot, .8f); }
        private void OnDestroy()
        {
            if (player != null) player.LocalShotRequested -= LocalShot;
            if (source != null) Destroy(source);
        }
        private void Update()
        {
            if (player == null || !player.IsSpawned) return;
            var round = NetworkHuntRound.Instance;
            if (round == null || !round.IsSpawned) { position = transform.position; return; }
            if (captured != player.Captured.Value)
            {
                captured = player.Captured.Value;
                if (captured)
                {
                    if (player.IsOwner) SeekAudioFeedback.Play(SeekCue.Capture);
                    else SeekAudioFeedback.PlayWorld(SeekCue.Capture, source, .65f);
                }
            }
            if (prop != player.PropId.Value)
            { prop = player.PropId.Value; if (prop >= 0) SeekAudioFeedback.PlayWorld(SeekCue.Morph, source, .4f); }
            if (!player.IsOwner && player.ShotCooldown.Value > shot + .5f) SeekAudioFeedback.PlayWorld(SeekCue.Shot, source, .65f);
            shot = player.ShotCooldown.Value;
            Vector3 delta = transform.position - position; position = transform.position;
            bool active = round.Phase.Value == HuntPhase.Hunting || (round.Phase.Value == HuntPhase.Ready && !player.Seeker.Value);
            if (active && !captured && !player.IsLocked && delta.magnitude < 2 && Mathf.Abs(delta.y) < .1f)
            {
                distance += new Vector2(delta.x, delta.z).magnitude;
                if (distance >= 1.4f && Time.unscaledTime >= nextStep)
                {
                    distance = 0; nextStep = Time.unscaledTime + .2f;
                    bool grounded = Physics.RaycastAll(transform.position + Vector3.up * .2f, Vector3.down, .45f, ~0, QueryTriggerInteraction.Ignore)
                        .Any(hit => !hit.transform.IsChildOf(transform) && hit.normal.y > .5f);
                    if (grounded) SeekAudioFeedback.PlayWorld(SeekCue.Step, source, .22f);
                }
            }
            else distance = 0;
        }
    }
}

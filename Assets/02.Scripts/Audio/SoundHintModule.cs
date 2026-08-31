using System;
using System.Collections;
using UnityEngine;
using SHIC.Core;
using SHIC.Hider;

namespace SHIC.Audio
{
    /// <summary>
    /// 도망자(탈주 로봇)에서 주기적으로 기계 이상음(고장음/스파크)을 방출하는 모듈
    /// </summary>
    public class SoundHintModule : MonoBehaviour
    {
        [Header("소리 방출 간격(초)")]
        [SerializeField] private float minInterval = 30f;
        [SerializeField] private float maxInterval = 60f;

        [Header("오디오 설정")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip[] glitchClips;
        [SerializeField] private float soundRadius = 25f;

        private HiderController hiderController;
        private Coroutine soundRoutine;
        private float nextSoundTimer = 0f;

        public float NextSoundTimer => nextSoundTimer;

        /// <summary>
        /// 전역 사운드 발생 이벤트 (발생 위치, 도망자 트랜스폼)
        /// </summary>
        public static event Action<Vector3, Transform> OnSoundEmittedGlobal;

        private void Awake()
        {
            hiderController = GetComponent<HiderController>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
        }

        private void Start()
        {
            if (hiderController != null)
            {
                hiderController.OnOverheatWarning += EmitSoundInstant;
            }

            soundRoutine = StartCoroutine(PeriodicSoundRoutine());
        }

        private void OnDestroy()
        {
            if (soundRoutine != null) StopCoroutine(soundRoutine);
            if (hiderController != null)
            {
                hiderController.OnOverheatWarning -= EmitSoundInstant;
            }
        }

        private IEnumerator PeriodicSoundRoutine()
        {
            while (true)
            {
                float waitTime = UnityEngine.Random.Range(minInterval, maxInterval);
                nextSoundTimer = waitTime;

                while (nextSoundTimer > 0f)
                {
                    // 탐색 단계이고 아직 잡히지 않은 상태일 때만 타이머 진행
                    if (GameManager.Instance == null || GameManager.Instance.CurrentState == GameState.Hunting)
                    {
                        if (hiderController == null || !hiderController.IsCaptured)
                        {
                            nextSoundTimer -= Time.deltaTime;
                        }
                    }
                    yield return null;
                }

                EmitSoundInstant();
            }
        }

        /// <summary>
        /// 즉시 고장음 발생 및 전역 이벤트 전파
        /// </summary>
        public void EmitSoundInstant()
        {
            if (hiderController != null && hiderController.IsCaptured) return;

            // 1. 3D 공간 음향 재생
            if (audioSource != null && glitchClips != null && glitchClips.Length > 0)
            {
                AudioClip clip = glitchClips[UnityEngine.Random.Range(0, glitchClips.Length)];
                audioSource.PlayOneShot(clip);
            }

            // 2. 술래 UI/레이더 인디케이터용 전역 이벤트 전달
            OnSoundEmittedGlobal?.Invoke(transform.position, transform);
            Debug.Log($"🔊 [SoundHintModule] 도망자 '{gameObject.name}' 이상 작동음 발생! 위치: {transform.position}");
        }
    }
}

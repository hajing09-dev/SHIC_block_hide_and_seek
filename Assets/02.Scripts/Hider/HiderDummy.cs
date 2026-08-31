using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using SHIC.Props;

namespace SHIC.Hider
{
    /// <summary>
    /// 무작위 사물 외형으로 위장한 채 고정되어 술래의 사격을 시험할 수 있는 더미 로봇.
    /// 피격과 배터리 보상은 함께 배치된 HiderController를 통해 기존 흐름을 그대로 사용한다.
    /// </summary>
    [RequireComponent(typeof(HiderController))]
    [RequireComponent(typeof(PropMorpher))]
    public class HiderDummy : MonoBehaviour
    {
        [Header("더미 설정")]
        [SerializeField] private bool disguiseOnStart = true;
        [SerializeField] private bool disableHiderControl = true;

        private HiderController hiderController;
        private PropMorpher propMorpher;

        public PropObject CurrentDisguiseSource { get; private set; }

        public event Action<PropObject> OnDisguiseChanged;

        private void Awake()
        {
            hiderController = GetComponent<HiderController>();
            propMorpher = GetComponent<PropMorpher>();
        }

        private IEnumerator Start()
        {
            // HiderController가 GameManager에 먼저 등록될 수 있도록 한 프레임 기다린다.
            yield return null;

            if (disguiseOnStart)
            {
                DisguiseAsRandomProp();
            }

            EnterFixedMode();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f3Key.wasPressedThisFrame)
            {
                DisguiseAsRandomProp();
            }
        }

        /// <summary>
        /// 현재 활성 씬의 유효한 PropObject 중 하나를 골라 외형을 복제한다.
        /// </summary>
        public bool DisguiseAsRandomProp()
        {
            if (propMorpher == null)
            {
                Debug.LogError("[HiderDummy] PropMorpher가 없어 위장할 수 없습니다.", this);
                return false;
            }

            PropObject[] sceneProps = FindObjectsByType<PropObject>(FindObjectsSortMode.None);
            List<PropObject> validProps = new List<PropObject>(sceneProps.Length);

            foreach (PropObject prop in sceneProps)
            {
                if (prop == null || !prop.isActiveAndEnabled || prop.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (prop.GetMesh() != null)
                {
                    validProps.Add(prop);
                }
            }

            if (validProps.Count == 0)
            {
                Debug.LogWarning("[HiderDummy] 씬에서 위장 가능한 PropObject를 찾지 못했습니다.", this);
                return false;
            }

            PropObject selectedProp = validProps[UnityEngine.Random.Range(0, validProps.Count)];
            if (!propMorpher.MorphTo(selectedProp))
            {
                return false;
            }

            CurrentDisguiseSource = selectedProp;
            OnDisguiseChanged?.Invoke(selectedProp);
            Debug.Log($"[HiderDummy] '{selectedProp.PropName}' 외형으로 위장하고 고정 대기합니다.", this);
            return true;
        }

        private void EnterFixedMode()
        {
            if (hiderController == null) return;

            if (!hiderController.IsLocked)
            {
                hiderController.ToggleLockMode();
            }

            if (disableHiderControl)
            {
                hiderController.enabled = false;
            }
        }
    }
}

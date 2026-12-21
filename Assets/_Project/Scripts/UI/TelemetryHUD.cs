using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using NemesisProtocol.Core;
using NemesisProtocol.AI;

namespace NemesisProtocol.UI
{
    public class TelemetryHUD : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject hudPanel;
        [SerializeField] private Slider[] actionProbabilityBars;
        [SerializeField] private Slider[] mutationBars;
        [SerializeField] private Text habitSummaryText;

        [Header("Data References")]
        [SerializeField] private HabitTracker habitTracker;

        [Header("Floor Heatmap")]
        [SerializeField] private Renderer floorRenderer;
        [SerializeField] private string heatmapCenterProperty = "_HeatmapCenter";
        [SerializeField] private string heatmapRadiusProperty = "_HeatmapRadius";
        [SerializeField] private string heatmapIntensityProperty = "_HeatmapIntensity";

        private bool isVisible;
        private MaterialPropertyBlock materialPropertyBlock;
        private int heatmapCenterId;
        private int heatmapRadiusId;
        private int heatmapIntensityId;

        private void Awake()
        {
            if (hudPanel != null)
            {
                hudPanel.SetActive(false);
            }

            materialPropertyBlock = new MaterialPropertyBlock();
            heatmapCenterId = Shader.PropertyToID(heatmapCenterProperty);
            heatmapRadiusId = Shader.PropertyToID(heatmapRadiusProperty);
            heatmapIntensityId = Shader.PropertyToID(heatmapIntensityProperty);
        }

        private void OnEnable()
        {
            CombatEvents.OnTelemetryUpdated += HandleTelemetryUpdate;
        }

        private void OnDisable()
        {
            CombatEvents.OnTelemetryUpdated -= HandleTelemetryUpdate;
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            {
                ToggleVisibility();
            }
        }

        public void ToggleVisibility()
        {
            isVisible = !isVisible;
            if (hudPanel != null)
            {
                hudPanel.SetActive(isVisible);
            }

            if (!isVisible && floorRenderer != null)
            {
                floorRenderer.GetPropertyBlock(materialPropertyBlock);
                materialPropertyBlock.SetFloat(heatmapIntensityId, 0f);
                floorRenderer.SetPropertyBlock(materialPropertyBlock);
            }
        }

        private void HandleTelemetryUpdate(BossTelemetrySnapshot snapshot)
        {
            if (actionProbabilityBars != null && snapshot.ActionProbabilities != null)
            {
                int count = Math.Min(actionProbabilityBars.Length, snapshot.ActionProbabilities.Length);
                for (int i = 0; i < count; i++)
                {
                    if (actionProbabilityBars[i] != null)
                    {
                        actionProbabilityBars[i].value = snapshot.ActionProbabilities[i];
                    }
                }
            }

            if (mutationBars != null)
            {
                if (mutationBars.Length > 0 && mutationBars[0] != null)
                    mutationBars[0].value = snapshot.CurrentHabits.MutationArmorLevel;

                if (mutationBars.Length > 1 && mutationBars[1] != null)
                    mutationBars[1].value = snapshot.CurrentHabits.MutationTailLevel;

                if (mutationBars.Length > 2 && mutationBars[2] != null)
                    mutationBars[2].value = snapshot.CurrentHabits.MutationAuraLevel;
            }

            if (habitSummaryText != null)
            {
                if (habitTracker != null)
                {
                    habitSummaryText.text = habitTracker.GetTopHabitSummary();
                }
                else
                {
                    HabitVector h = snapshot.CurrentHabits;
                    habitSummaryText.text =
                        $"Dodge: L:{h.DodgeLeftRatio:F2} R:{h.DodgeRightRatio:F2} B:{h.DodgeBackRatio:F2}\n" +
                        $"Combat: Ranged:{h.RangedUptimeRatio:F2} Melee:{h.MeleeGreedRatio:F2}";
                }
            }

            if (floorRenderer != null && isVisible)
            {
                floorRenderer.GetPropertyBlock(materialPropertyBlock);
                materialPropertyBlock.SetVector(heatmapCenterId, snapshot.PredictedPlayerPos);

                float radius = Mathf.Clamp(snapshot.PredictionConfidence * 8f, 1.5f, 10f);
                materialPropertyBlock.SetFloat(heatmapRadiusId, radius);

                float intensity = Mathf.Clamp01(snapshot.PredictionConfidence);
                materialPropertyBlock.SetFloat(heatmapIntensityId, intensity);

                floorRenderer.SetPropertyBlock(materialPropertyBlock);
            }
        }
    }
}

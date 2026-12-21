using System;
using UnityEngine;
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
        
        [Header("Shader Properties")]
        [SerializeField] private Material floorMaterial;
        [SerializeField] private string heatmapCenterProperty = "_HeatmapCenter";
        [SerializeField] private string heatmapRadiusProperty = "_HeatmapRadius";
        [SerializeField] private string heatmapIntensityProperty = "_HeatmapIntensity";

        private bool isVisible = false;
        private MaterialPropertyBlock materialPropertyBlock;

        private void Awake()
        {
            // Initialize the HUD to be hidden
            if (hudPanel != null)
            {
                hudPanel.SetActive(false);
            }
            
            // Create a property block for the floor material
            materialPropertyBlock = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            CombatEvents.OnTelemetryUpdated += HandleTelemetryUpdate;
            UnityEngine.InputSystem.Keyboard.current.tabKey.wasPressedThisFrame += ToggleVisibility;
        }

        private void OnDisable()
        {
            CombatEvents.OnTelemetryUpdated -= HandleTelemetryUpdate;
            UnityEngine.InputSystem.Keyboard.current.tabKey.wasPressedThisFrame -= ToggleVisibility;
        }

        private void ToggleVisibility()
        {
            isVisible = !isVisible;
            if (hudPanel != null)
            {
                hudPanel.SetActive(isVisible);
            }
        }

        private void HandleTelemetryUpdate(BossTelemetrySnapshot snapshot)
        {
            // Update action probability bars (6 bars)
            if (actionProbabilityBars != null && snapshot.ActionProbabilities != null)
            {
                for (int i = 0; i < Math.Min(actionProbabilityBars.Length, snapshot.ActionProbabilities.Length); i++)
                {
                    if (actionProbabilityBars[i] != null)
                    {
                        actionProbabilityBars[i].value = snapshot.ActionProbabilities[i];
                    }
                }
            }

            // Update mutation bars (3 bars for Obsidian Armor, Hunter Tail IK, Kinetic Fissure Aura)
            if (mutationBars != null)
            {
                if (mutationBars.Length > 0 && mutationBars[0] != null)
                {
                    mutationBars[0].value = snapshot.CurrentHabits.MutationArmorLevel;
                }
                if (mutationBars.Length > 1 && mutationBars[1] != null)
                {
                    mutationBars[1].value = snapshot.CurrentHabits.MutationTailLevel;
                }
                if (mutationBars.Length > 2 && mutationBars[2] != null)
                {
                    mutationBars[2].value = snapshot.CurrentHabits.MutationAuraLevel;
                }
            }

            // Update habit summary text
            if (habitSummaryText != null)
            {
                // Since we don't have a GetTopHabitSummary method in HabitTracker, 
                // we'll display the current habits as a simple text summary
                habitSummaryText.text = $"Dodge: L:{snapshot.CurrentHabits.DodgeLeftRatio:F2} R:{snapshot.CurrentHabits.DodgeRightRatio:F2} B:{snapshot.CurrentHabits.DodgeBackRatio:F2}\n" +
                                       $"Combat: Ranged:{snapshot.CurrentHabits.RangedUptimeRatio:F2} Melee:{snapshot.CurrentHabits.MeleeGreedRatio:F2}";
            }

            // Update floor heatmap shader properties using MaterialPropertyBlock
            if (floorMaterial != null && snapshot.PredictedPlayerPos != Vector3.zero)
            {
                // Get the current property block from the material
                floorMaterial.GetPropertyBlock(materialPropertyBlock);
                
                // Set the heatmap center
                materialPropertyBlock.SetVector(heatmapCenterProperty, snapshot.PredictedPlayerPos);
                
                // Set the heatmap radius based on prediction confidence
                float radius = Mathf.Clamp(snapshot.PredictionConfidence * 10f, 1f, 20f);
                materialPropertyBlock.SetFloat(heatmapRadiusProperty, radius);
                
                // Set the heatmap intensity based on prediction confidence
                float intensity = Mathf.Clamp(snapshot.PredictionConfidence * 2f, 0.5f, 2f);
                materialPropertyBlock.SetFloat(heatmapIntensityProperty, intensity);
                
                // Apply the updated property block back to the material
                floorMaterial.SetPropertyBlock(materialPropertyBlock);
            }
        }
    }
}
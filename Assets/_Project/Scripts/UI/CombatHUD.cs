using UnityEngine;
using UnityEngine.UI;
using NemesisProtocol.Core;
using NemesisProtocol.AI;
using NemesisProtocol.Player;

namespace NemesisProtocol.UI
{
    /// <summary>
    /// Full dark-fantasy combat HUD: Player/Boss HP bars, crossbow cooldown bar,
    /// active mutation badges, boss DNA generation, round result banner, and DNA share controls.
    /// </summary>
    public class CombatHUD : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private HealthComponent bossHealth;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private BossAgent bossAgent;

        [Header("UI Elements")]
        [SerializeField] private Slider playerHpBar;
        [SerializeField] private Slider playerStaminaBar;
        [SerializeField] private Slider bossHpBar;
        [SerializeField] private Slider rangedCooldownBar;
        [SerializeField] private Text flaskCounterText;
        [SerializeField] private Text bossTitleText;
        [SerializeField] private Text activeMutationsText;
        [SerializeField] private Text statusBannerText;
        [SerializeField] private Text roundCounterText;
        [SerializeField] private Text dnaStatusText;
        [SerializeField] private InputField dnaInputField;

        private float bannerClearTime = -1f;
        private int playerWins;
        private int bossWins;
        private bool roundScored;
        private float armorLvl;
        private float tailLvl;
        private float auraLvl;

        private void OnEnable()
        {
            CombatEvents.OnPlayerDamaged += HandlePlayerDamaged;
            CombatEvents.OnBossDamaged += HandleBossDamaged;
            CombatEvents.OnMutationLevelChanged += HandleMutationChanged;
        }

        private void OnDisable()
        {
            CombatEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            CombatEvents.OnBossDamaged -= HandleBossDamaged;
            CombatEvents.OnMutationLevelChanged -= HandleMutationChanged;
        }

        private void Update()
        {
            if (playerHpBar != null && playerHealth != null)
                playerHpBar.value = playerHealth.NormalizedHp;

            if (playerStaminaBar != null && playerController != null)
                playerStaminaBar.value = playerController.StaminaNormalized;

            if (flaskCounterText != null && playerController != null)
                flaskCounterText.text = $"FLASKS: {playerController.FlasksRemaining} / {playerController.MaxFlasks} [R]";

            if (bossHpBar != null && bossHealth != null)
                bossHpBar.value = bossHealth.NormalizedHp;

            if (rangedCooldownBar != null && playerController != null)
                rangedCooldownBar.value = 1f - playerController.RangedCooldownNormalized;

            if (playerHealth != null && bossHealth != null && !playerHealth.IsDead && !bossHealth.IsDead)
                roundScored = false;

            if (bossTitleText != null)
            {
                int gen = bossAgent != null && bossAgent.Adapter != null ? bossAgent.Adapter.Generation : 0;
                bossTitleText.text = $"VEXARION, THE ADAPTIVE WYRM  •  DNA GEN {gen}";
            }

            if (activeMutationsText != null)
            {
                string badges = "";
                if (armorLvl >= 0.35f) badges += $"[OBSIDIAN ARMOR {armorLvl * 100f:F0}%]  ";
                if (tailLvl >= 0.35f) badges += $"[HUNTER TAIL {tailLvl * 100f:F0}%]  ";
                if (auraLvl >= 0.35f) badges += $"[KINETIC AURA {auraLvl * 100f:F0}%]";
                activeMutationsText.text = badges;
            }

            if (roundCounterText != null)
            {
                roundCounterText.text = $"HUNTER {playerWins}  —  {bossWins} WYRM";
            }

            if (statusBannerText != null && bannerClearTime > 0f && Time.time >= bannerClearTime)
            {
                statusBannerText.text = string.Empty;
                bannerClearTime = -1f;
            }
        }

        private void HandleMutationChanged(MutationType type, float level)
        {
            switch (type)
            {
                case MutationType.ObsidianArmor: armorLvl = level; break;
                case MutationType.HunterTailIK: tailLvl = level; break;
                case MutationType.KineticFissureAura: auraLvl = level; break;
            }
        }

        private void HandlePlayerDamaged(float amount)
        {
            if (playerHealth != null && playerHealth.IsDead && !roundScored)
            {
                roundScored = true;
                bossWins++;
                ShowBanner("HUNTER SLAIN — VEXARION EVOLVES...");
            }
        }

        private void HandleBossDamaged(float amount, bool isRanged)
        {
            if (bossHealth != null && bossHealth.IsDead && !roundScored)
            {
                roundScored = true;
                playerWins++;
                ShowBanner("WYRM FELLED — ADAPTING FOR NEXT ROUND...");
            }
        }

        private void ShowBanner(string message, float duration = 3.0f)
        {
            bannerClearTime = Time.time + duration;
            if (statusBannerText != null)
                statusBannerText.text = message;
        }

        public void OnExportDNAClicked()
        {
            if (bossAgent == null || bossAgent.Adapter == null)
                return;

            string code = BossDNAPersistence.EncodeDNA(bossAgent.Adapter);
            if (dnaInputField != null)
                dnaInputField.text = code;

            GUIUtility.systemCopyBuffer = code;
            if (dnaStatusText != null)
                dnaStatusText.text = $"Copied NEMS DNA (Gen {bossAgent.Adapter.Generation})";
        }

        public void OnImportDNAClicked()
        {
            if (bossAgent == null || bossAgent.Adapter == null || dnaInputField == null)
                return;

            string raw = dnaInputField.text;
            byte[] decoded = BossDNAPersistence.DecodeDNA(raw);
            if (decoded == null)
            {
                if (dnaStatusText != null)
                    dnaStatusText.text = "Invalid NEMS- code.";
                return;
            }

            bossAgent.Adapter.DeserializeDNA(decoded);
            BossDNAPersistence.SaveDNA(bossAgent.Adapter);
            if (dnaStatusText != null)
                dnaStatusText.text = $"Loaded DNA (Gen {bossAgent.Adapter.Generation})";
        }
    }
}

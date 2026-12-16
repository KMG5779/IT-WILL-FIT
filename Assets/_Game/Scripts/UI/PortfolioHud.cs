using UnityEngine;
using UnityEngine.UI;

namespace ItWillFit
{
    public sealed class PortfolioHud : MonoBehaviour
    {
        [SerializeField] private PortfolioJob job;
        [SerializeField] private ElevatorController elevator;
        [SerializeField] private ElevatorCondition condition;
        [SerializeField] private Text timer;
        [SerializeField] private Text progress;
        [SerializeField] private Text status;
        [SerializeField] private GameObject resultOverlay;
        [SerializeField] private Text resultTitle;
        [SerializeField] private Text resultDetails;
        [SerializeField] private AudioSource warningSource;

        private AudioClip warning;
        private int lastSecond = -1;
        private int lastLoaded = -1;
        private int lastDestroyed = -1;
        private int lastOpening = -1;
        private int lastHp = -1;
        private string lastMessage;
        private bool closingAnnounced;

        private void Awake()
        {
            const int rate = 16000;
            var samples = new float[(int)(rate * .20f)];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / rate;
                float envelope = Mathf.Clamp01(time * 160f) * (1f - (float)i / samples.Length);
                samples[i] = .27f * envelope * Mathf.Sin(2f * Mathf.PI * (time < .085f ? 560f : 840f) * time);
            }
            warning = AudioClip.Create("Door closing cue", samples.Length, 1, rate, false);
            warning.SetData(samples, 0);
        }

        private void OnEnable() => job.Finished += ShowResult;
        private void OnDisable() => job.Finished -= ShowResult;
        private void OnDestroy() => Destroy(warning);

        private void LateUpdate()
        {
            int seconds = Mathf.CeilToInt(job.TimeRemaining);
            if (seconds != lastSecond)
            {
                lastSecond = seconds;
                timer.text = $"{seconds / 60:00}:{seconds % 60:00}";
            }

            if (job.ScheduleClosing && !closingAnnounced && job.State == PortfolioJobState.Working)
            {
                closingAnnounced = true;
                timer.color = new Color(1f, .64f, .27f);
                warningSource.PlayOneShot(warning);
                lastMessage = null;
            }

            int opening = Mathf.RoundToInt(elevator.ActualOpenRatio * 100f);
            if (opening != lastOpening || job.Loaded != lastLoaded ||
                job.Destroyed != lastDestroyed || condition.CurrentHp != lastHp)
            {
                lastLoaded = job.Loaded;
                lastDestroyed = job.Destroyed;
                lastOpening = opening;
                lastHp = condition.CurrentHp;
                string lost = lastDestroyed > 0 ? $"  LOST {lastDestroyed}" : string.Empty;
                progress.text = $"CARGO {lastLoaded}/{job.Required}{lost}   DOOR {opening}%   LIFT {lastHp}/{condition.MaxHp}";
            }
            if (job.Message != lastMessage)
            {
                lastMessage = job.Message;
                status.text = closingAnnounced && job.State == PortfolioJobState.Working
                    ? $"TIMED CLOSING ACTIVE\n{lastMessage}" : lastMessage;
            }
        }

        private void ShowResult(PortfolioSettlement result)
        {
            resultOverlay.SetActive(true);
            resultTitle.text = result.Outcome switch
            {
                PortfolioOutcome.Delivered => "DELIVERY COMPLETE",
                PortfolioOutcome.PartialDelivery => "PARTIAL DELIVERY",
                _ => "SHIFT FAILED"
            };
            resultTitle.color = result.Outcome switch
            {
                PortfolioOutcome.Delivered => new Color(.7f, .93f, .66f),
                PortfolioOutcome.PartialDelivery => new Color(1f, .76f, .4f),
                _ => new Color(1f, .59f, .40f)
            };
            string reason = result.Outcome switch
            {
                PortfolioOutcome.Delivered => "All cargo secured. Operator clear.",
                PortfolioOutcome.PartialDelivery => $"Delivered {result.DeliveredCount}/{result.RequiredCount} items.",
                PortfolioOutcome.TimeExpired => "The shift ran out of time.",
                PortfolioOutcome.PlayerDown => "The operator is out of HP.",
                PortfolioOutcome.CargoLost => "All required cargo was destroyed.",
                _ => "The elevator needs repairs."
            };
            resultDetails.text = $"{reason}\n\nBase pay     +${result.Pay:N0}\nCargo loss     −${result.CargoLoss:N0}\n" +
                $"Lift repair     −${result.RepairCost:N0}\n\nNET PAY     {Money(result.Net)}";
        }

        private static string Money(int value) => value < 0 ? $"−${-value:N0}" : $"${value:N0}";
    }
}

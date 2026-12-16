using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    public sealed class CargoPrototypeControls : MonoBehaviour
    {
        [SerializeField] private GameplayInput input;
        [SerializeField] private ElevatorController elevator;
        [SerializeField] private ElevatorCargoZone cargoZone;
        [SerializeField] private Text doorStateLabel;
        [SerializeField] private Text overlapLabel;
        [SerializeField] private Text blockedWarning;

        private void OnEnable()
        {
            if (input != null)
                input.RestartPressed += RestartScene;
            if (elevator != null)
            {
                elevator.StateChanged += ShowDoorState;
                ShowDoorState(elevator.State);
            }
            if (cargoZone != null)
            {
                cargoZone.OverlapCountChanged += ShowOverlapCount;
                ShowOverlapCount(cargoZone.OverlapCount);
            }
        }

        private void OnDisable()
        {
            if (input != null)
                input.RestartPressed -= RestartScene;
            if (elevator != null)
                elevator.StateChanged -= ShowDoorState;
            if (cargoZone != null)
                cargoZone.OverlapCountChanged -= ShowOverlapCount;
        }

        private void ShowDoorState(ElevatorDoorState state)
        {
            if (doorStateLabel != null)
                doorStateLabel.text = $"Door State  {state}";
            if (blockedWarning != null)
                blockedWarning.enabled = state == ElevatorDoorState.Blocked ||
                    (state == ElevatorDoorState.Opening && blockedWarning.enabled);
        }

        private void ShowOverlapCount(int count)
        {
            if (overlapLabel != null)
                overlapLabel.text = $"Cargo Zone Overlap  {count}";
        }

        private void RestartScene()
        {
            Scene scene = gameObject.scene;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            if (scene.buildIndex >= 0)
                SceneManager.LoadScene(scene.buildIndex);
#endif
        }
    }
}

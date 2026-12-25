using UnityEngine;

namespace ChalkEngine.Game
{
    public sealed class EraserView : MonoBehaviour
    {
        [SerializeField] private RunController run;
        [SerializeField] private Transform eraser;
        [SerializeField] private float sweepCenter = 2.8f;
        [SerializeField] private float sweepHeight = 3.6f;
        [SerializeField] private float sweepSpeed = 1.6f;

        private float phase;

        private void LateUpdate()
        {
            if (run.Session == null) return;
            var state = run.Session.Eraser;
            foreach (Transform part in transform)
                if (part.gameObject.activeSelf != state.Exists) part.gameObject.SetActive(state.Exists);
            transform.position = new Vector3(state.X, 0f, 0f);
            if (!state.IsActive) return;
            phase += Time.deltaTime * sweepSpeed * Mathf.Max(1f, state.Speed);
            eraser.localPosition = new Vector3(-0.1f, sweepCenter + run.View.Lift + Mathf.Sin(phase) * sweepHeight, 0f);
            eraser.localRotation = Quaternion.Euler(0f, 0f, Mathf.Cos(phase) * 8f);
        }
    }
}

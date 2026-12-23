using UnityEngine;

namespace IdleX.Warnings
{
    public class WarningHost : MonoBehaviour
    {
        private float _next;

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.2f;
            StackWarnings.Poll();
        }
    }
}

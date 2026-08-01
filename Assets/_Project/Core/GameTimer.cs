using System;
using UnityEngine;

namespace FarcoDiagnosis.Core
{
    public class GameTimer : MonoBehaviour
    {
        public event Action<float> OnTick;      // remaining seconds
        public event Action OnTimeUp;

        float _remaining;
        bool _running;

        public void StartTimer(float durationSeconds)
        {
            _remaining = durationSeconds;
            _running = true;
        }

        public void StopTimer() => _running = false;

        void Update()
        {
            if (!_running) return;

            _remaining -= Time.deltaTime;
            OnTick?.Invoke(Mathf.Max(_remaining, 0f));

            if (_remaining <= 0f)
            {
                _running = false;
                OnTimeUp?.Invoke();
            }
        }
    }
}

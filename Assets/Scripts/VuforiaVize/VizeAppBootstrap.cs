using UnityEngine;

namespace MuzafferHoca.AR.Vize
{
    /// <summary>
    /// Vize uygulamasi acilis ayarlari: 60 FPS hedefi ve canli demo sirasinda ekran kapanmasini engelleme.
    /// Yonerge geregi menu, buton, analitik veya internet erisimi bulunmaz.
    /// </summary>
    [DisallowMultipleComponent]
    public class VizeAppBootstrap : MonoBehaviour
    {
        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}

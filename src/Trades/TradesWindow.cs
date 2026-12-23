using UnityEngine;

namespace IdleX.Trades
{
    public class TradesWindow : MonoBehaviour
    {
        private void Update()
        {
            TradeTracker.Tick();
            CollectionBoxTab.Tick();
        }
    }
}

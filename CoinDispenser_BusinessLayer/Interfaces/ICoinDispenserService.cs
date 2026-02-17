using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CoinDispenser_BusinessLayer.Interfaces
{
    public interface ICoinDispenserService
    {
        public Task<Dictionary<int, int>> CalculateMinimumCoins(int[] denominations, int amount, Guid? correlationId);
    }
}

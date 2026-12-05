using System;

namespace Uconomy.Models
{
    [Serializable]
    public class SalaryTier
    {
        public string GroupId { get; set; } = "default";
        public decimal Amount { get; set; } = 15m;

        public SalaryTier()
        {
        }

        public SalaryTier(string groupId, decimal amount)
        {
            GroupId = groupId;
            Amount = amount;
        }
    }
}

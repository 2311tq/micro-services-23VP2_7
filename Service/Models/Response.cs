namespace Service.Models
{
        public class MoneyValidationResponse
        {
            public string RequestId { get; set; }

            public string UserId { get; set; }

            public List<string> MoneyIds { get; set; }

            public List<string> ValidMoneyIds { get; set; }

            public List<string> InvalidMoneyIds { get; set; }

        public string? ErrorMessage { get; set; }
        }
    
}

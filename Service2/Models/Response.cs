namespace Service2.Models
{
    public class MoneyValidationResponse
    {
        public string RequestId { get; set; }
        public string UserId { get; set; }

        public List<string> ValidMoneyIds { get; set; } = new();
    }
}
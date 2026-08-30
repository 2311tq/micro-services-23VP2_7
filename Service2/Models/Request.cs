
    namespace Service.Models
    {
        public class MoneyValidationRequest
        {
         
                public string RequestId { get; set; }      
                public string UserId { get; set; }         
                public string EMail { get; set; }          
                public List<string> MoneyIds { get; set; }
            
        }
    }



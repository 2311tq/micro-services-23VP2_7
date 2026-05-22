namespace Service2.Models
{
    namespace Service.Models
    {
        public class MoneyValidationRequest
        {
         
                public string RequestId { get; set; }      // для трассировки запроса
                public string UserId { get; set; }         // создаваемый пользователь
                public string EMail { get; set; }          // нужен для проверки уникальности
                public List<string> MoneyIds { get; set; } // монеты, которые хочет пользователь
            
        }
    }

}

using Service.Models;
namespace Service2.GraphQL
{
    public class GraphQL
    {
        public class UserGraphQL
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string UserName { get; set; }
            public string EMail { get; set; }
            public string Country { get; set; }
            public List<Money> MoneyCollection { get; set; }
        }
    }
}

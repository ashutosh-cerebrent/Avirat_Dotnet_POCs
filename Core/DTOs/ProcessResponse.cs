namespace AgentHub.Core.DTOs
{
    public class ProcessResponse
    {
        public string CorrelationId { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? Error { get; set; }
        public string? Summary { get; set; }
        public object? Output { get; set; }
        public RequestCard RequestCard { get; set; } = new RequestCard();
    }


    public class RequestCard
    {
        public string? Id { get; set; }
        public string? AgentId { get; set; }
        public string? ConversationId { get; set; }
    }
}

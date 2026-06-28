namespace MonitoringBanjir.Models;

public class ChatMessage
{
    public string Text { get; set; } = string.Empty;
    public bool IsUser { get; set; }
    public DateTime Timestamp { get; set; }
    
    // Properti pembantu untuk UI Binding
    public string SenderName => IsUser ? "Anda" : "AI Asisten";
    public string Alignment => IsUser ? "End" : "Start";
    public Color BackgroundColor => IsUser ? Color.FromArgb("#0088FF") : Color.FromArgb("#1E293B");
    public Color TextColor => IsUser ? Colors.White : Colors.White;
    public string FormattedTime => Timestamp.ToString("HH:mm");
}

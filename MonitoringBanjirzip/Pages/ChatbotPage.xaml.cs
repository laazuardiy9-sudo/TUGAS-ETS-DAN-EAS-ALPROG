using System.Collections.ObjectModel;
using MonitoringBanjir.Models;
using MonitoringBanjir.Services;

namespace MonitoringBanjir.Pages;

public partial class ChatbotPage : ContentPage
{
    private readonly GeminiChatService _chatService;
    public ObservableCollection<ChatMessage> Messages { get; set; } = new();

    public ChatbotPage(GeminiChatService chatService)
    {
        InitializeComponent();
        _chatService = chatService;
        BindingContext = this;

        // Pesan sambutan
        Messages.Add(new ChatMessage
        {
            Text = "Halo! Saya Asisten AI HIDROWATCH. Ada yang bisa saya bantu terkait informasi banjir, evakuasi, atau penggunaan aplikasi?",
            IsUser = false,
            Timestamp = DateTime.Now
        });
    }

    private async void OnSendClicked(object sender, EventArgs e)
    {
        var text = MessageEntry.Text;
        if (string.IsNullOrWhiteSpace(text)) return;

        // Hapus histori sebelumnya
        Messages.Clear();

        // 1. Tambahkan pesan user ke UI
        var userMsg = new ChatMessage
        {
            Text = text,
            IsUser = true,
            Timestamp = DateTime.Now
        };
        Messages.Add(userMsg);
        MessageEntry.Text = string.Empty;
        ScrollToBottom();

        // 2. Tampilkan loading
        LoadingIndicator.IsVisible = true;
        LoadingIndicator.IsRunning = true;

        // 3. Panggil Gemini API
        var replyText = await _chatService.SendMessageAsync(text);

        // 4. Sembunyikan loading
        LoadingIndicator.IsVisible = false;
        LoadingIndicator.IsRunning = false;

        // 5. Tambahkan respons AI ke UI
        var aiMsg = new ChatMessage
        {
            Text = replyText,
            IsUser = false,
            Timestamp = DateTime.Now
        };
        Messages.Add(aiMsg);
        ScrollToBottom();
    }

    private async void OnBackClicked(object sender, EventArgs e)
    {
        await Navigation.PopModalAsync();
    }

    private void ScrollToBottom()
    {
        if (Messages.Count > 0)
        {
            ChatCollectionView.ScrollTo(Messages.Last(), position: ScrollToPosition.End, animate: true);
        }
    }
}

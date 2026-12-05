using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WenChat5.ViewModels;

namespace WenChat5.Views;

public partial class ChatView : UserControl
{
    private readonly ChatViewModel _viewModel;

    public ChatViewModel ViewModel => _viewModel;

    public ChatView()
    {
        InitializeComponent();
        _viewModel = new ChatViewModel(App.Graph);
        DataContext = _viewModel;
        _viewModel.Messages.CollectionChanged += (_, _) => ScrollToBottom();
    }

    private void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        // 回车直接发送消息（Shift+回车才可换行）
        if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift)
        {
            if (_viewModel.SendCommand.CanExecute(null))
                _viewModel.SendCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void ScrollToBottom()
    {
        MessageScrollViewer.Dispatcher.Invoke(() =>
        {
            MessageScrollViewer.ScrollToBottom();
        });
    }
}

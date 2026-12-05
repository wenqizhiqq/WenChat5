using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using WenChat5.Models;
using WenChat5.Services;

namespace WenChat5.ViewModels;

public class ChatViewModel : INotifyPropertyChanged
{
    private string _inputText = string.Empty;
    private bool _isThinking;
    private string _status = "就绪 · 输入消息开始对话";

    private readonly ChatService _chatService;
    private readonly DispatcherTimer _stepTimer;
    private readonly DispatcherTimer _typeTimer;

    private Queue<ThinkingStep> _pendingSteps = new();
    private ChatMessage? _currentThinkingMessage;
    private ChatMessage? _currentAnswerMessage;
    private string _pendingAnswer = string.Empty;
    private int _typeIndex;

    public ObservableCollection<ChatMessage> Messages { get; } = new();

    public string InputText
    {
        get => _inputText;
        set { _inputText = value; OnPropertyChanged(); }
    }

    public bool IsThinking
    {
        get => _isThinking;
        set
        {
            _isThinking = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsNotThinking));
            SendCommand.RaiseCanExecuteChanged();
        }
    }

    public bool IsNotThinking => !IsThinking;

    public string Status
    {
        get => _status;
        set { _status = value; OnPropertyChanged(); }
    }

    public RelayCommand SendCommand { get; }
    public ICommand ClearCommand { get; }

    public event EventHandler<string>? MessageSent;
    public event EventHandler<string>? ThinkingStep;
    public event EventHandler<bool>? AnswerState;

    public ChatViewModel(KnowledgeGraphService? graph = null)
    {
        _chatService = new ChatService(graph ?? new KnowledgeGraphService());
        SendCommand = new RelayCommand(_ => Send(), _ => IsNotThinking);
        ClearCommand = new RelayCommand(_ => Clear());

        _stepTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        _stepTimer.Tick += OnStepTimerTick;
        _typeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
        _typeTimer.Tick += OnTypeTimerTick;
    }

    private void Send()
    {
        var input = InputText.Trim();
        if (string.IsNullOrEmpty(input) || IsThinking) return;

        InputText = string.Empty;
        IsThinking = true;
        Status = "正在思考...";

        Messages.Add(new ChatMessage { Role = ChatMessageRole.User, Content = input });
        MessageSent?.Invoke(this, input);

        var thinkingMsg = new ChatMessage { Role = ChatMessageRole.Thinking, IsStreaming = true };
        Messages.Add(thinkingMsg);
        _currentThinkingMessage = thinkingMsg;

        var steps = _chatService.BuildThinkingSteps(input);
        _pendingSteps = new Queue<ThinkingStep>(steps);
        _pendingAnswer = _chatService.BuildAnswer(input);

        _stepTimer.Start();
    }

    private void OnStepTimerTick(object? sender, EventArgs e)
    {
        if (_currentThinkingMessage == null) return;

        foreach (var step in _currentThinkingMessage.ThinkingSteps)
        {
            step.IsActive = false;
            step.IsComplete = true;
        }

        if (_pendingSteps.Count > 0)
        {
            var step = _pendingSteps.Dequeue();
            step.IsActive = true;
            _currentThinkingMessage.ThinkingSteps.Add(step);
            Status = $"思考中：{step.Title}...";
            ThinkingStep?.Invoke(this, step.Content);
        }
        else
        {
            _stepTimer.Stop();
            _currentThinkingMessage.IsStreaming = false;
            Status = "正在生成回答...";
            AnswerState?.Invoke(this, true);
            ThinkingStep?.Invoke(this, "准备回答...");

            _currentAnswerMessage = new ChatMessage { Role = ChatMessageRole.Assistant, IsStreaming = true };
            Messages.Add(_currentAnswerMessage);

            _typeIndex = 0;
            _typeTimer.Start();
        }
    }

    private void OnTypeTimerTick(object? sender, EventArgs e)
    {
        if (_currentAnswerMessage == null) return;

        if (_typeIndex < _pendingAnswer.Length)
        {
            _currentAnswerMessage.Content += _pendingAnswer[_typeIndex++];
        }
        else
        {
            _typeTimer.Stop();
            _currentAnswerMessage.IsStreaming = false;
            _currentAnswerMessage = null;
            IsThinking = false;
            Status = "就绪 · 输入消息继续对话";
            AnswerState?.Invoke(this, false);
        }
    }

    private void Clear()
    {
        if (IsThinking) return;
        Messages.Clear();
        Status = "就绪 · 输入消息开始对话";
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected virtual void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

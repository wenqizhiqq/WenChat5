using System.Windows;
using WenChat5.ViewModels;

namespace WenChat5;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;

        _viewModel.Simulator.StatusChanged += (_, _) => UpdateEmptyHint();
        _viewModel.Simulator.ProcessCompleted += (_, _) => UpdateEmptyHint();

        ChatPanel.ViewModel.MessageSent += (_, text) => _viewModel.StartVisionFromChat(text);
        ChatPanel.ViewModel.ThinkingStep += (_, text) =>
            Dispatcher.Invoke(() => _viewModel.AddLiveThought(text));
        ChatPanel.ViewModel.AnswerState += (_, preparing) =>
            Dispatcher.Invoke(() => _viewModel.IsPreparingAnswer = preparing);

        CanvasContainer.SizeChanged += OnCanvasSizeChanged;
        Loaded += (_, _) =>
        {
            _viewModel.CanvasWidth = CanvasContainer.ActualWidth;
            _viewModel.CanvasHeight = CanvasContainer.ActualHeight;

            // 有记忆就先"回忆"，在旧网络基础上继续自发思考；没有记忆则从零开始
            if (_viewModel.RestoredFromMemory)
                _viewModel.Simulator.ResumeAuto();
            else
                _viewModel.Simulator.StartAuto();

            SimPanel.Bind(_viewModel.Simulation, _viewModel.Imagination);
            _viewModel.Imagination.Start();
            _viewModel.Simulation.Start();
            UpdateEmptyHint();
        };

        // 关闭时把大脑状态写进长期记忆，下次启动可以回忆
        Closing += (_, _) =>
        {
            _viewModel.Imagination.Stop();
            _viewModel.SaveMemory();
        };
    }

    private void OnCanvasSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _viewModel.CanvasWidth = e.NewSize.Width;
        _viewModel.CanvasHeight = e.NewSize.Height;
    }

    private void UpdateEmptyHint()
    {
        Dispatcher.Invoke(() =>
        {
            EmptyHint.Visibility = _viewModel.Nodes.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        });
    }
}

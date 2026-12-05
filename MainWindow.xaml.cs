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
            // 启动后大脑自发持续思考，无需输入
            _viewModel.Simulator.StartAuto();
            SimPanel.Bind(_viewModel.Simulation, _viewModel.MindImage);
            _viewModel.Simulation.Start();
            UpdateEmptyHint();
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

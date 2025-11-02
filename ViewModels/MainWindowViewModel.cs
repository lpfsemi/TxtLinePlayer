using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Series;
using Prism.Commands;
using Prism.Mvvm;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Windows.Shapes;
using TxtLinePlayer.Models;

namespace TxtLinePlayer.ViewModels
{
    public class MainWindowViewModel : BindableBase
    {
        private readonly LinePlayerService _service;

        public MainWindowViewModel()
        {
            _service = new LinePlayerService();
            _service.LineRead += Service_LineRead;
            _service.FileFinished += Service_FileFinished;

            Files = new ObservableCollection<string>();

            OpenFileCommand = new DelegateCommand(DoOpenFile);
            AddFilesCommand = new DelegateCommand<string[]>(DoAddFiles);
            RemoveFileCommand = new DelegateCommand(DoRemoveSelected, () => SelectedFileIndex >= 0).ObservesProperty(() => SelectedFileIndex);
            StartCommand = new DelegateCommand(DoStart, () => CanStart).ObservesProperty(() => CanStart);
            PauseCommand = new DelegateCommand(DoPause, () => CanPause).ObservesProperty(() => CanPause);
            ResumeCommand = new DelegateCommand(DoResume, () => CanResume).ObservesProperty(() => CanResume);
            StopCommand = new DelegateCommand(DoStop, () => CanStop).ObservesProperty(() => CanStop);
            PlayNextCommand = new DelegateCommand(DoPlayNext);
            RefreshKeywordCommand = new DelegateCommand(RefreshKeywordStats);

            Interval = 1000;
            IsLooping = false;
            AppendHistory = false;

            InitPlot();
        }

        #region Bindable props
        public ObservableCollection<string> Files { get; }

        private int _selectedFileIndex = -1;
        public int SelectedFileIndex
        {
            get => _selectedFileIndex;
            set
            {
                SetProperty(ref _selectedFileIndex, value);
                RaisePropertyChanged(nameof(CanStart));
                RaisePropertyChanged(nameof(CanPause));
                RaisePropertyChanged(nameof(CanResume));
                RaisePropertyChanged(nameof(CanStop));
            }
        }

        private string _currentFileName = string.Empty;
        public string CurrentFileName
        {
            get => _currentFileName;
            set => SetProperty(ref _currentFileName, value);
        }

        private string _status = "状态：等待文件";
        public string Status { get => _status; set => SetProperty(ref _status, value); }

        private string _currentLine = string.Empty;
        public string CurrentLine { get => _currentLine; set => SetProperty(ref _currentLine, value); }

        private string _history = string.Empty;
        public string History { get => _history; set => SetProperty(ref _history, value); }

        private int _interval;
        public int Interval { get => _interval; set => SetProperty(ref _interval, Math.Max(50, value)); }

        private bool _appendHistory;
        public bool AppendHistory { get => _appendHistory; set => SetProperty(ref _appendHistory, value); }

        private bool _isPlaying;
        public bool IsPlaying { get => _isPlaying; set => SetProperty(ref _isPlaying, value); }

        private bool _isPaused;
        public bool IsPaused { get => _isPaused; set => SetProperty(ref _isPaused, value); }

        private bool _isLooping;
        public bool IsLooping { get => _isLooping; set => SetProperty(ref _isLooping, value); }

        private int _totalLines;
        public int TotalLines { get => _totalLines; set => SetProperty(ref _totalLines, value); }

        private int _totalChars;
        public int TotalChars { get => _totalChars; set => SetProperty(ref _totalChars, value); }

        private int _currentLineChars;
        public int CurrentLineChars { get => _currentLineChars; set => SetProperty(ref _currentLineChars, value); }

        private PlotModel? _plotModel;
        public PlotModel? PlotModel { get => _plotModel; set => SetProperty(ref _plotModel, value); }
        private ObservableCollection<KeyValuePair<string, int>> _keywordStats = new();
        public ObservableCollection<KeyValuePair<string, int>> KeywordStats
        {
            get => _keywordStats;
            set => SetProperty(ref _keywordStats, value);
        }

        private ObservableCollection<string> _lines = new();
        public ObservableCollection<string> Lines
        {
            get => _lines;
            set => SetProperty(ref _lines, value);
        }
        #endregion

        #region Commands
        public DelegateCommand OpenFileCommand { get; }
        public DelegateCommand<string[]> AddFilesCommand { get; }
        public DelegateCommand RemoveFileCommand { get; }
        public DelegateCommand StartCommand { get; }
        public DelegateCommand PauseCommand { get; }
        public DelegateCommand ResumeCommand { get; }
        public DelegateCommand StopCommand { get; }
        public DelegateCommand PlayNextCommand { get; }
        public DelegateCommand RefreshKeywordCommand { get; }
        #endregion

        private bool _canStart = true;
        public bool CanStart
        {
            get => _canStart;
            set => SetProperty(ref _canStart, value);
        }

        private bool _canPause;
        public bool CanPause
        {
            get => _canPause;
            set => SetProperty(ref _canPause, value);
        }

        private bool _canResume;
        public bool CanResume
        {
            get => _canResume;
            set => SetProperty(ref _canResume, value);
        }

        private bool _canStop;
        public bool CanStop
        {
            get => _canStop;
            set => SetProperty(ref _canStop, value);
        }


        private LineSeries? _seriesIndex;
        private LineSeries? _seriesTime;

        private void InitPlot()
        {
            var pm = new PlotModel { Title = "实时曲线（行号 + 时间双轴）" };

            var indexAxis = new LinearAxis { Position = AxisPosition.Bottom, Title = "Line Index", Key = "IndexAxis" };
            pm.Axes.Add(indexAxis);

            var timeAxis = new DateTimeAxis { Position = AxisPosition.Top, Title = "Time (top)", Key = "TimeAxis", StringFormat = "HH:mm:ss" };
            pm.Axes.Add(timeAxis);

            var yAxis = new LinearAxis { Position = AxisPosition.Left, Title = "Value" };
            pm.Axes.Add(yAxis);

            _seriesIndex = new LineSeries { Title = "Value vs Index", XAxisKey = "IndexAxis" };
            _seriesTime = new LineSeries { Title = "Value vs Time", XAxisKey = "TimeAxis" };

            pm.Series.Add(_seriesIndex);
            pm.Series.Add(_seriesTime);

            PlotModel = pm;
        }

        private void DoAddFiles(string[] paths)
        {
            if (paths == null || paths.Length == 0) return;
            var valid = paths.Where(p => File.Exists(p)).ToArray();
            if (valid.Length == 0) return;
            var added = false;
            foreach (var p in valid)
            {
                if (!Files.Contains(p))
                {
                    Files.Add(p);
                    added = true;
                }
            }
            if (added)
            {
                _service.AddFiles(valid);
                if (SelectedFileIndex < 0) SelectedFileIndex = 0;
                RaisePropertyChanged(nameof(Files));
            }
        }

        private void DoRemoveSelected()
        {
            if (SelectedFileIndex >= 0 && SelectedFileIndex < Files.Count)
            {
                var path = Files[SelectedFileIndex];
                Files.RemoveAt(SelectedFileIndex);
                _service.ClearFiles();
                _service.AddFiles(Files);
                SelectedFileIndex = Files.Count > 0 ? 0 : -1;
            }
        }

        private void DoOpenFile()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*", Multiselect = true };
            if (dlg.ShowDialog() == true)
            {
                DoAddFiles(dlg.FileNames);
            }
        }

        private void RefreshKeywordStats()
        {
            if (Lines == null || Lines.Count == 0)
                return;

            var wordCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var line in Lines)
            {
                var words = line.Split(new[] { ' ', ',', '.', ';', ':', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var w in words)
                {
                    if (w.Length <= 2) continue; // 忽略短词
                    if (wordCounts.ContainsKey(w))
                        wordCounts[w]++;
                    else
                        wordCounts[w] = 1;
                }
            }

            KeywordStats = new ObservableCollection<KeyValuePair<string, int>>(
                wordCounts.OrderByDescending(k => k.Value).Take(50)
            );
        }

        private void DoStart()
        {
            if (Files.Count == 0) { Status = "请先添加文件"; return; }
            if (SelectedFileIndex < 0) SelectedFileIndex = 0;

            _service.LoadFileAt(SelectedFileIndex);
            var stats = _service.GetCurrentFileStats();
            TotalLines = stats.totalLines;
            TotalChars = stats.totalChars;
            Lines = new ObservableCollection<string>(File.ReadAllLines(Files[SelectedFileIndex]));
            CurrentFileName = System.IO.Path.GetFileName(Files[SelectedFileIndex]);
            _seriesIndex?.Points.Clear();
            _seriesTime?.Points.Clear();
            PlotModel?.InvalidatePlot(true);
            History = string.Empty;

            _service.PlayCurrentFile(Interval);
            IsPlaying = true;
            CanStart = false;
            CanPause = true;
            CanResume = false;
            CanStop = true;
            Status = $"播放：{CurrentFileName}";
        }

        private void DoPause()
        {
            if (!IsPlaying) return;
            _service.Pause();
            IsPlaying = false;
            CanStart = false;
            CanPause = false;
            CanResume = true;
            CanStop = true;
            Status = "已暂停";
        }

        private void DoResume()
        {
            if (!IsPlaying) return;
            _service.Resume();
            IsPlaying = true;
            CanStart = false;
            CanPause = true;
            CanResume = false;
            CanStop = true;
            Status = "继续播放";
        }

        private void DoStop()
        {
            _service.Stop();
            IsPlaying = false;
            CanStart = true;
            CanPause = false;
            CanResume = false;
            CanStop = false;
            Status = "已停止并重置";
        }

        private void DoPlayNext()
        {
            if (Files.Count == 0) return;
            var next = (SelectedFileIndex + 1) % Files.Count;
            SelectedFileIndex = next;
            DoStart();
        }

        private void Service_LineRead(object? sender, LineReadEventArgs e)
        {
            CurrentLine = e.LineText;
            CurrentLineChars = e.LineText?.Length ?? 0;
            if (AppendHistory)
            {
                if (!string.IsNullOrEmpty(History)) History += System.Environment.NewLine;
                History += e.LineText;
            }

            // parse numeric value
            double value = ParseValue(e.LineText);

            _seriesIndex?.Points.Add(new DataPoint(e.LineNumber, value));
            _seriesTime?.Points.Add(new DataPoint(DateTimeAxis.ToDouble(e.Timestamp), value));

            const int maxPoints = 2000;
            if (_seriesIndex != null && _seriesIndex.Points.Count > maxPoints)
            {
                _seriesIndex.Points.RemoveAt(0);
                _seriesTime?.Points.RemoveAt(0);
            }

            PlotModel?.InvalidatePlot(true);
            Status = $"播放：{System.IO.Path.GetFileName(e.FilePath)} 行 {e.LineNumber}";
        }

        private void Service_FileFinished(object? sender, string filePath)
        {
            var curIndex = Files.IndexOf(filePath);
            if (curIndex < 0) curIndex = SelectedFileIndex;
            var nextIndex = curIndex + 1;
            if (nextIndex >= Files.Count)
            {
                if (IsLooping && Files.Count > 0)
                {
                    nextIndex = 0;
                }
                else
                {
                    IsPlaying = false;
                    CanStart = true;
                    CanPause = false;
                    CanResume = false;
                    CanStop = false;
                    Status = "所有文件已播放完毕";
                    return;
                }
            }
            SelectedFileIndex = nextIndex;
            _service.LoadFileAt(SelectedFileIndex);
            var stats = _service.GetCurrentFileStats();
            TotalLines = stats.totalLines;
            TotalChars = stats.totalChars;
            CurrentFileName = System.IO.Path.GetFileName(Files[SelectedFileIndex]);
            _seriesIndex?.Points.Clear();
            _seriesTime?.Points.Clear();
            PlotModel?.InvalidatePlot(true);
            History = string.Empty;
            _service.PlayCurrentFile(Interval);
        }

        private double ParseValue(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return 0;
            var parts = line.Split(new char[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var p in parts)
            {
                if (double.TryParse(p, out double v)) return v;
            }
            return line.Length;
        }
    }
}

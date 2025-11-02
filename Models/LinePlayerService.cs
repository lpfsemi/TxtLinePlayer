using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Threading;

namespace TxtLinePlayer.Models
{
    public class LineReadEventArgs : EventArgs
    {
        public int LineNumber { get; set; }
        public string LineText { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
        public string FilePath { get; set; } = string.Empty;
    }

    /// <summary>
    /// Service supports loading multiple files and playing them sequentially.
    /// Emits LineRead for each line and FileFinished when a file is done.
    /// </summary>
    public class LinePlayerService : IDisposable
    {
        private List<string> _files = new();
        private List<string> _currentFileLines = new();
        private int _fileIndex = -1;
        private int _lineIndex = 0;
        private DispatcherTimer? _timer;
        private bool _isPaused = false;

        public event EventHandler<LineReadEventArgs>? LineRead;
        public event EventHandler<string>? FileFinished; // file path

        public IReadOnlyList<string> Files => _files.AsReadOnly();
        public int CurrentFileIndex => _fileIndex;

        public void AddFiles(IEnumerable<string> paths)
        {
            foreach (var p in paths)
            {
                if (File.Exists(p) && !_files.Contains(p)) _files.Add(p);
            }
        }

        public void ClearFiles()
        {
            _files.Clear();
            _fileIndex = -1;
            _currentFileLines.Clear();
            _lineIndex = 0;
        }

        public void LoadFileAt(int index, Encoding? encoding = null)
        {
            if (index < 0 || index >= _files.Count) throw new ArgumentOutOfRangeException(nameof(index));
            _fileIndex = index;
            var path = _files[_fileIndex];
            encoding ??= DetectEncoding(path);  // 自动检测编码
            _currentFileLines = File.ReadAllLines(path, encoding).ToList();
            _lineIndex = 0;
        }

        public static Encoding DetectEncoding(string filename)
        {
            // 默认 UTF-8
            var defaultEncoding = Encoding.UTF8;

            using (var fs = new FileStream(filename, FileMode.Open, FileAccess.Read))
            {
                // BOM检测
                if (fs.Length >= 3)
                {
                    byte[] bom = new byte[4];
                    fs.Read(bom, 0, 4);

                    // UTF-8 BOM
                    if (bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF)
                        return Encoding.UTF8;

                    // UTF-16 LE BOM
                    if (bom[0] == 0xFF && bom[1] == 0xFE)
                        return Encoding.Unicode;

                    // UTF-16 BE BOM
                    if (bom[0] == 0xFE && bom[1] == 0xFF)
                        return Encoding.BigEndianUnicode;

                    // UTF-32 LE BOM
                    if (bom[0] == 0xFF && bom[1] == 0xFE && bom[2] == 0x00 && bom[3] == 0x00)
                        return Encoding.UTF32;

                    // UTF-32 BE BOM
                    if (bom[0] == 0x00 && bom[1] == 0x00 && bom[2] == 0xFE && bom[3] == 0xFF)
                        return new UTF32Encoding(true, true);
                }

                // 如果没有 BOM，可使用简单的 heuristics 检测 GBK / ANSI / UTF-8
                fs.Position = 0;
                byte[] buffer = new byte[Math.Min(1000, fs.Length)];
                fs.Read(buffer, 0, buffer.Length);

                // 尝试 UTF-8
                try
                {
                    Encoding.UTF8.GetString(buffer);
                    return Encoding.UTF8;
                }
                catch { }

                // 默认返回系统 ANSI 编码（通常为 GBK）
                return Encoding.Default;
            }
        }


        public (int totalLines, int totalChars) GetCurrentFileStats()
        {
            return (_currentFileLines?.Count ?? 0, _currentFileLines?.Sum(s => s.Length) ?? 0);
        }

        public void PlayCurrentFile(int intervalMs)
        {
            if (_fileIndex < 0 || _fileIndex >= _files.Count) return;
            if (_currentFileLines == null || _currentFileLines.Count == 0) return;

            StopTimer();
            _isPaused = false;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(50, intervalMs)) };
            _timer.Tick += Timer_Tick;
            _timer.Start();

            // immediately emit first line
            EmitCurrentLine();
            _lineIndex++;
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            if (_isPaused) return;

            if (_lineIndex >= _currentFileLines.Count)
            {
                StopTimer();
                var finishedPath = _files.ElementAtOrDefault(_fileIndex) ?? string.Empty;
                FileFinished?.Invoke(this, finishedPath);
                return;
            }

            EmitCurrentLine();
            _lineIndex++;
        }

        private void EmitCurrentLine()
        {
            var text = _currentFileLines.ElementAtOrDefault(_lineIndex) ?? string.Empty;
            LineRead?.Invoke(this, new LineReadEventArgs
            {
                FilePath = _files.ElementAtOrDefault(_fileIndex) ?? string.Empty,
                LineNumber = _lineIndex + 1,
                LineText = text,
                Timestamp = DateTime.Now
            });
        }

        public void Pause() => _isPaused = true;
        public void Resume() => _isPaused = false;

        public void Stop()
        {
            StopTimer();
            _lineIndex = 0;
            _isPaused = false;
        }

        public void RestartCurrent(int intervalMs)
        {
            Stop();
            PlayCurrentFile(intervalMs);
        }

        public void NextFile(int intervalMs)
        {
            if (_files.Count == 0) return;
            var next = (_fileIndex + 1) % _files.Count;
            LoadFileAt(next);
            PlayCurrentFile(intervalMs);
        }

        public void StopTimer()
        {
            if (_timer != null)
            {
                _timer.Stop();
                _timer.Tick -= Timer_Tick;
                _timer = null;
            }
        }

        public void Dispose()
        {
            StopTimer();
        }
    }
}

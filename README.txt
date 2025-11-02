TxtLinePlayerDemo_MultiFile_OxyPlot
-----------------------------------

.NET 8 WPF app using Prism.DryIoc and OxyPlot.
Multi-file playback version.

Features:
- Drag & drop multiple TXT files or use '添加文件' to add.
- File list on the left; select file to play.
- Plays files sequentially; supports loop-all mode.
- Label shows current line (auto-wrapping).
- TextBox retained for drag-drop instructions (read-only).
- OxyPlot shows two series: Value vs LineIndex (bottom X) and Value vs Time (top X).
- Play / Pause / Resume / Stop / Next controls, speed slider (100-2000 ms).
- Total lines, total chars, current line chars statistics.
- IsPlaying and IsPaused states in ViewModel.

Usage:
1. Open TxtLinePlayerDemo.csproj in Visual Studio 2022+.
2. Restore NuGet packages (Prism.DryIoc.Wpf, OxyPlot.Wpf).
3. Build and run.

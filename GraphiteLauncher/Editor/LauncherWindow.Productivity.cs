// Publisher: Abhiraj Singh
using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace GraphiteLauncher.Editor;

internal sealed partial class LauncherWindow
{
    private long _endTick, _pausedMs;
    private string _session = "";

    private void StartTimer(object sender, RoutedEventArgs e)
    {
        bool focus = (string)((Button)sender).Tag == "25";
        _session = focus ? "Focus" : "Break";
        _endTick = Environment.TickCount64 + (focus ? 25 : 5) * 60000L;
        _pausedMs = 0;
        PauseTimer.Content = "Pause";
        PauseTimer.IsEnabled = true;
        UpdateTimer();
    }

    private void ToggleTimer(object sender, RoutedEventArgs e)
    {
        if (_endTick != 0)
        {
            UpdateTimer();
            if (_endTick == 0) return;
            _pausedMs = Math.Max(1, _endTick - Environment.TickCount64);
            _endTick = 0;
            PauseTimer.Content = "Resume";
        }
        else if (_pausedMs > 0)
        {
            _endTick = Environment.TickCount64 + _pausedMs;
            _pausedMs = 0;
            PauseTimer.Content = "Pause";
        }
    }

    private void ResetTimer(object sender, RoutedEventArgs e)
    {
        _endTick = _pausedMs = 0;
        PauseTimer.IsEnabled = false;
        PauseTimer.Content = "Pause";
        TimeLeft.Text = "25:00";
        Title = "Graphite Launcher";
    }

    private void UpdateTimer()
    {
        if (_endTick == 0) return;
        long seconds = Math.Max(0, (_endTick - Environment.TickCount64 + 999) / 1000);
        TimeLeft.Text = TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss", CultureInfo.InvariantCulture);
        Title = $"{_session} {TimeLeft.Text} - Graphite Launcher";
        if (seconds != 0) return;
        _endTick = 0;
        PauseTimer.IsEnabled = false;
        Title = _session + " complete - Graphite Launcher";
        if (QuietSwitch.IsChecked != true) System.Media.SystemSounds.Asterisk.Play();
    }

    private string NotePath => Path.Combine(Path.GetDirectoryName(_store.FilePath)!, "quick-note.txt");
    private string _savedNote = "";

    private void LoadNote()
    {
        try
        {
            if (File.Exists(NotePath)) QuickNote.Text = File.ReadAllText(NotePath);
            _savedNote = QuickNote.Text;
            QuickNote.TextChanged += (_, _) => NoteState.Text = QuickNote.Text == _savedNote ? "" : "Unsaved";
        }
        catch (Exception ex)
        {
            QuickNote.IsReadOnly = true;
            SaveNoteButton.IsEnabled = false;
            NoteState.Text = ex.Message;
        }
    }

    private void SaveNote(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(NotePath)!);
            string temp = NotePath + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, QuickNote.Text);
                File.Move(temp, NotePath, overwrite: true);
            }
            finally { File.Delete(temp); }
            _savedNote = QuickNote.Text;
            NoteState.Text = "Saved";
        }
        catch (Exception ex) { NoteState.Text = ex.Message; }
    }
}

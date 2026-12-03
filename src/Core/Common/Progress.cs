using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace PBCord
{
    public interface IProgressSink
    {
        void Phase(string text, int total);
        void Report(int current);
    }

    public class NullProgress : IProgressSink
    {
        public static readonly NullProgress Instance = new NullProgress();
        public void Phase(string text, int total) { }
        public void Report(int current) { }
    }

    /// <summary>
    /// Немодальное окно прогресса. Revit API однопоточный, поэтому расчёт идёт в главном потоке,
    /// окно обновляется через Refresh() без обработки очереди команд.
    /// Отмена временно отключена до реализации безопасного механизма.
    /// </summary>
    public class ProgressForm : Form, IProgressSink
    {
        readonly Label _lblPhase, _lblCount;
        readonly ProgressBar _bar;
        readonly Button _btnCancel;
        readonly Stopwatch _total = Stopwatch.StartNew();
        readonly Stopwatch _tick = Stopwatch.StartNew();
        long _last = -1000;
        int _max = 1;
        string _phase = "Подготовка…";

        public bool CancelRequested { get; private set; }

        public ProgressForm()
        {
            Text = VersionInfo.Product + " " + VersionInfo.Short;
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ControlBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(480, 156);

            _lblPhase = new Label { Left = 12, Top = 42, Width = 456, AutoEllipsis = true, Text = "Подготовка…" };
            _bar = new ProgressBar { Left = 12, Top = 68, Width = 456, Height = 22, Minimum = 0, Maximum = 1 };
            _lblCount = new Label { Left = 12, Top = 98, Width = 330 };
            _btnCancel = new Button { Text = "Отмена", Left = 368, Top = 118, Width = 100, Height = 28 };
            _btnCancel.Click += (s, e) =>
            {
                CancelRequested = true;
                _btnCancel.Enabled = false;
                _btnCancel.Text = "Отмена…";
            };
            _btnCancel.Enabled = false;
            _btnCancel.Text = "Расчёт…";
            var heading = new Label { Left = 12, Top = 8, Width = 456, Height = 30, Text = "Выполнение проверки", Font = new Font("Segoe UI Semibold", 14f) };
            heading.Disposed += (s,e) => heading.Font.Dispose();
            Controls.AddRange(new Control[] { heading, _lblPhase, _bar, _lblCount, _btnCancel });
            FluentTheme.Apply(this, false);
        }

        public void Phase(string text, int total)
        {
            _max = Math.Max(1, total);
            _phase = text ?? "";
            _lblPhase.Text = _phase;
            _bar.Value = 0;
            _bar.Maximum = _max;
            _last = -1000;
            Pump(0);
        }

        public void Report(int current)
        {
            long t = _tick.ElapsedMilliseconds;
            if (t - _last < 100 && current < _max) return;
            _last = t;
            Pump(current);
        }

        void Pump(int current)
        {
            int v = Math.Max(0, Math.Min(current, _max));
            var snapshot = new WFAS.Diagnostics.ProgressSnapshot(_phase, v, _max);
            _bar.Value = snapshot.Completed;
            TimeSpan el = _total.Elapsed;
            _lblCount.Text = $"{v} из {_max}  ({100.0 * snapshot.Fraction.GetValueOrDefault():0}%)   {(int)el.TotalMinutes:00}:{el.Seconds:00}";
            Refresh();
            if (CancelRequested) throw new OperationCanceledException();
        }
    }
}

using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace Remy;

/// <summary>
/// A small box to talk to Remy, which can grow to show the whole conversation. Closing only hides
/// it, so the conversation is still there next time. Remy never waits for it.
/// </summary>
public sealed class ChatWindow : Window
{
    // Longer answers do not fit in the speech bubble.
    const int BubbleLength = 160;

    readonly PetWindow _pet;
    readonly Ollama _ollama;
    readonly Memory _memory;
    readonly Tools _tools;
    readonly Conversation _talk;
    readonly TextBox _history = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 280,
        Padding = new Thickness(4), Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed,
    };
    readonly TextBox _input = new() { TextWrapping = TextWrapping.Wrap, MaxHeight = 90, MaxLength = 2000, Padding = new Thickness(3), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly TextBox _facts = new()
    {
        AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 160,
        MaxLength = Memory.MaxLength, Padding = new Thickness(4), Margin = new Thickness(0, 6, 0, 8),
    };
    readonly Button _send = Button("Send"), _stop = Button("Stop"), _more = Button("More"), _open = Button("Memory");
    readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _chatPage, _memoryPage;
    // The question before Remy changes something.
    readonly TextBlock _question = new() { FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _details = new() { TextWrapping = TextWrapping.Wrap };
    readonly Button _yes = Button(""), _no = Button("No");
    readonly Border _card;
    TaskCompletionSource<bool>? _approval;
    CancellationTokenSource? _reply;
    bool _loading;

    public ChatWindow(PetWindow pet, Ollama ollama, Memory memory, Tools tools)
    {
        (_pet, _ollama, _memory, _tools, _talk) = (pet, ollama, memory, tools, new Conversation(ollama, memory, tools, Approve));
        Title = "Chat with Remy";
        Width = 380;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;

        AutomationProperties.SetName(_history, "Conversation");
        AutomationProperties.SetName(_input, "Ask Remy something");
        AutomationProperties.SetName(_facts, "What Remy remembers");
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);

        var hint = new TextBlock { Text = "Ask Remy something...", Foreground = Brushes.Gray, Margin = new Thickness(6, 4, 0, 0), IsHitTestVisible = false };
        _input.TextChanged += (_, _) => hint.Visibility = _input.Text == "" ? Visibility.Visible : Visibility.Hidden;
        _send.IsDefault = true;
        _send.Click += (_, _) => Ask();
        _stop.Visibility = Visibility.Collapsed;
        _stop.Click += (_, _) => CancelReply();
        _more.Click += (_, _) => Expand(_history.Visibility != Visibility.Visible);
        _open.Click += (_, _) => OpenMemory();
        _chatPage = new StackPanel { Children = { _history, Row(new Grid { Children = { _input, hint } }, _send, _stop) } };

        Button save = Button("Save"), clear = Button("Clear all"), back = Button("Back");
        save.Click += (_, _) => SaveMemory();
        // Nothing is lost until Save.
        clear.Click += (_, _) => { _facts.Clear(); Tell("Press Save to forget everything, or Back to keep it."); };
        back.Click += (_, _) => CloseMemory();
        _memoryPage = new StackPanel
        {
            Visibility = Visibility.Collapsed,
            Children =
            {
                new TextBlock { Text = "What Remy remembers, one fact per line. You can also write \"remember that ...\" in the chat.", TextWrapping = TextWrapping.Wrap },
                _facts,
                Row(new Border(), clear, save, back),
            },
        };
        var bottom = Row(_status, _open, _more);
        bottom.Margin = new Thickness(0, 8, 0, 0);
        _yes.Click += (_, _) => _approval?.TrySetResult(true);
        _no.Click += (_, _) => _approval?.TrySetResult(false);
        var answers = Row(new Border(), _no, _yes);
        answers.Margin = new Thickness(0, 8, 0, 0);
        _card = new Border
        {
            BorderBrush = Brushes.DarkOrange, BorderThickness = new Thickness(1), Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 10), Visibility = Visibility.Collapsed,
            Child = new StackPanel
            {
                Children = { _question, new ScrollViewer { Content = _details, MaxHeight = 220, Margin = new Thickness(0, 6, 0, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, answers },
            },
        };
        Content = new StackPanel { Margin = new Thickness(12), Children = { _card, _chatPage, _memoryPage, bottom } };

        // Also notices when Ollama was started in the meantime.
        Activated += (_, _) => GetReady();
        SizeChanged += (_, e) => StayOnScreen(e.NewSize.Height - e.PreviousSize.Height);
    }

    IntPtr Handle => new WindowInteropHelper(this).EnsureHandle();

    /// <summary>Opens beside Remy, or comes to the front.</summary>
    public void Open()
    {
        if (!IsVisible)
        {
            // Before showing, so it does not flash elsewhere; the size is only known afterwards.
            Place();
            Show();
            Place();
        }
        Activate();
        ((UIElement)(_approval is not null ? _no : _memoryPage.IsVisible ? _facts : _input)).Focus();
    }

    /// <summary>Stops a reply, and clears what is left of the last one from the bubble.</summary>
    public void CancelReply()
    {
        // A change to a file takes a moment and is never stopped halfway; its result still has to be shown.
        if (_tools.IsChanging) return;
        _reply?.Cancel();
        _pet.Talk(null);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Ignored when the whole app closes.
        e.Cancel = true;
        CancelReply();
        Hide();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        if (_memoryPage.IsVisible) CloseMemory();
        else if (_reply is not null) CancelReply();
        else Close();
    }

    void Place()
    {
        var area = Forms.Screen.FromRectangle(_pet.Pet).WorkingArea;
        OverlayWindow.Move(Handle, Motion.ChatSpot(_pet.Pet, OverlayWindow.BoundsOf(Handle).Size, area));
    }

    /// <summary>Grows upwards in the lower half of the screen, and never off the screen.</summary>
    void StayOnScreen(double grown)
    {
        if (!IsVisible || WindowState == WindowState.Minimized) return;
        var bounds = OverlayWindow.BoundsOf(Handle);
        var area = Forms.Screen.FromRectangle(bounds).WorkingArea;
        int pixels = (int)Math.Round(grown * VisualTreeHelper.GetDpi(this).DpiScaleY);
        if (bounds.Top + (bounds.Height - pixels) / 2 > area.Top + area.Height / 2) bounds.Y -= pixels;
        OverlayWindow.Move(Handle, Motion.KeepInside(bounds, area));
    }

    void Expand(bool open)
    {
        _history.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        _more.Content = open ? "Less" : "More";
        _history.ScrollToEnd();
    }

    /// <summary>Loads the model while the user is still typing.</summary>
    async void GetReady()
    {
        if (_reply is not null || _loading) return;
        _loading = true;
        Tell("Getting ready...");
        string? problem = null;
        try { await _ollama.Load(default); }
        catch (AssistantException e) { problem = e.Message; }
        _loading = false;
        if (_reply is null) Tell(problem ?? "Ready", problem is not null);
    }

    async void Ask()
    {
        string question = _input.Text.Trim(), words = "";
        if (question == "" || _reply is not null) return;
        using var reply = _reply = new CancellationTokenSource();
        _input.Clear();
        (_send.Visibility, _stop.Visibility) = (Visibility.Collapsed, Visibility.Visible);
        Write($"{(_history.Text == "" ? "" : "\n\n")}You: {question}\n");
        Tell("Thinking...");
        _pet.Talk(Pose.Think, "Hmm...");

        void Hear(string more)
        {
            // Words that were already on their way when the user stopped the reply.
            if (reply.IsCancellationRequested) return;
            if (words == "")
            {
                Tell("Answering...");
                Write("Remy: ");
            }
            words += more;
            Write(more);
            // The bubble has no room for it, is not there, or it is a list to pick from.
            if (words.Length > BubbleLength || words.Contains('\n') || !_pet.IsVisible) Expand(true);
            _pet.Talk(Pose.Speak, Brief(words));
        }

        string? problem = null;
        try { await _talk.Ask(question, Hear, reply.Token); }
        catch (OperationCanceledException) { }
        catch (AssistantException e) { problem = e.Message; }
        _reply = null;
        (_send.Visibility, _stop.Visibility) = (Visibility.Visible, Visibility.Collapsed);

        if (reply.IsCancellationRequested)
        {
            Write(words == "" ? "(stopped)" : " (stopped)");
            Tell("Stopped.");
        }
        else if (problem is not null)
        {
            Write(words == "" ? $"({problem})" : $"\n({problem})");
            Tell(problem, true);
            _pet.Talk(Pose.Confused, Brief(problem), ReadingTime(problem));
            // Ready to try again.
            if (words == "" && _input.Text == "")
            {
                _input.Text = question;
                _input.CaretIndex = question.Length;
            }
        }
        else
        {
            Tell("Ready");
            _pet.Talk(Pose.Speak, Brief(words), ReadingTime(words));
        }
    }

    /// <summary>Shows exactly what will happen and waits for a button. Only that button is a yes: not Enter, not typed words.</summary>
    async Task<bool> Approve(Deed deed, CancellationToken cancel)
    {
        var approval = _approval = new(TaskCreationOptions.RunContinuationsAsynchronously);
        (_question.Text, _details.Text, _yes.Content) = (deed.Title, deed.Details, deed.Yes);
        // Screen readers say this when the button gets the focus.
        foreach (var button in new[] { _yes, _no }) AutomationProperties.SetHelpText(button, $"{deed.Title} {deed.Details}");
        _yes.IsEnabled = false;
        _card.Visibility = Visibility.Visible;
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        // So that Enter and Space mean no.
        _no.Focus();
        Tell("Waiting for your answer...");
        _pet.Talk(Pose.Ask, "Shall I? Please look in the chat.");
        using var stop = cancel.Register(() => approval.TrySetResult(false));
        try
        {
            // A click or key that was meant for something else must not approve.
            await Task.WhenAny(approval.Task, Task.Delay(700));
            _yes.IsEnabled = true;
            return await approval.Task;
        }
        finally
        {
            _card.Visibility = Visibility.Collapsed;
            _approval = null;
            _input.Focus();
            Tell("Thinking...");
            _pet.Talk(Pose.Think, "Hmm...");
        }
    }

    static string Brief(string words) => words.Length > BubbleLength ? "That's a long one! It's in the chat." : words.Trim();

    static TimeSpan ReadingTime(string words) => TimeSpan.FromSeconds(Math.Clamp(words.Length / 12.0, 3, 12));

    void Write(string text)
    {
        _history.AppendText(text);
        _history.ScrollToEnd();
    }

    void Tell(string status, bool isProblem = false)
    {
        _status.Text = status;
        _status.Foreground = isProblem ? Brushes.Firebrick : Brushes.DimGray;
        UIElementAutomationPeer.FromElement(_status)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    void OpenMemory()
    {
        try { _facts.Text = string.Join("\n", _memory.Read()); }
        catch (AssistantException e)
        {
            Tell(e.Message, true);
            return;
        }
        ShowMemory(true);
        _facts.Focus();
    }

    void SaveMemory()
    {
        try { _memory.Save(_facts.Text.Split('\n')); }
        catch (AssistantException e)
        {
            Tell(e.Message, true);
            return;
        }
        CloseMemory();
        Tell("Memory saved.");
    }

    void CloseMemory()
    {
        ShowMemory(false);
        Tell(_reply is null ? "Ready" : "Answering...");
        _input.Focus();
    }

    void ShowMemory(bool open)
    {
        _memoryPage.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        _chatPage.Visibility = _open.Visibility = _more.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
    }

    static Button Button(string text) => new() { Content = text, MinWidth = 60, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };

    /// <summary>The first part takes the room that the buttons leave.</summary>
    static DockPanel Row(UIElement wide, params Button[] buttons)
    {
        var row = new DockPanel();
        foreach (var button in buttons.Reverse())
        {
            DockPanel.SetDock(button, Dock.Right);
            row.Children.Add(button);
        }
        row.Children.Add(wide);
        return row;
    }
}

using System.Runtime.InteropServices;
using static Malco.Launcher.Native;

namespace Malco.Launcher;

internal enum UiButton
{
    None = 0,
    Update = 101,
    Later,
    Retry,
    Download,
    Close,
    Cancel
}

internal enum WorkOutcome
{
    Completed,
    Cancelled,
    Failed
}

internal sealed unsafe class UpdateWindow : IDisposable
{
    private const string ClassName = "Malco.Launcher.Window";
    private const uint WindowStyle = WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX;
    private const int ClientWidth = 560;
    private const int NotesClientHeight = 430;
    private const int CompactClientHeight = 200;
    private static UpdateWindow? _active;
    private static bool _registered;

    private readonly Texts _texts;
    private readonly nint _hwnd;
    private readonly nint _heading;
    private readonly nint _message;
    private readonly nint _notes;
    private readonly nint _status;
    private readonly nint _progress;
    private readonly Dictionary<UiButton, nint> _buttons = [];
    private UiButton[] _visible = [];
    private nint _font;
    private nint _headingFont;
    private uint _dpi;
    private int _clientHeight;
    private UiButton _clicked;
    private CancellationTokenSource? _cancel;
    private long _received;
    private long _total;
    private bool _hasNotes;
    private bool _hasMessage;
    private bool _hasProgress;

    public UpdateWindow(Texts texts)
    {
        _texts = texts;
        _active = this;
        var instance = GetModuleHandle(0);
        var controls = new INITCOMMONCONTROLSEX { dwSize = (uint)sizeof(INITCOMMONCONTROLSEX), dwICC = 0x20 };
        InitCommonControlsEx(&controls);
        Register(instance);
        _hwnd = CreateWindowEx(0, ClassName, texts.WindowTitle, WindowStyle,
            unchecked((int)0x80000000), unchecked((int)0x80000000), 100, 100, 0, 0, instance, 0);
        if (_hwnd == 0) throw new InvalidOperationException("window creation failed: " + Marshal.GetLastPInvokeError());

        _heading = Child("STATIC", WS_VISIBLE | SS_NOPREFIX, 0, 0);
        _message = Child("STATIC", SS_NOPREFIX, 0, 0);
        _notes = Child("EDIT", WS_TABSTOP | WS_VSCROLL | ES_MULTILINE | ES_READONLY | ES_AUTOVSCROLL, WS_EX_CLIENTEDGE, 0);
        _status = Child("STATIC", SS_NOPREFIX, 0, 0);
        _progress = Child("msctls_progress32", 0, 0, 0);
        SendMessage(_progress, PBM_SETRANGE32, 0, 1000);
        foreach (var button in Enum.GetValues<UiButton>().Where(button => button != UiButton.None))
        {
            _buttons[button] = Child("BUTTON", WS_TABSTOP | BS_PUSHBUTTON, 0, (int)button);
            SetWindowText(_buttons[button], Label(button));
        }

        nint large = 0, small = 0;
        if (ExtractIconEx(Environment.ProcessPath ?? "", 0, &large, &small, 1) > 0)
        {
            SendMessage(_hwnd, WM_SETICON, 1, large);
            SendMessage(_hwnd, WM_SETICON, 0, small);
        }

        _dpi = GetDpiForWindow(_hwnd);
        ApplyFonts();
        PlaceOnMonitor(CompactClientHeight);
    }

    public UiButton Ask(string heading, string message, string? notes, params UiButton[] buttons)
    {
        _clicked = UiButton.None;
        SetContent(heading, message, notes);
        _hasProgress = false;
        Show(_status, false);
        Show(_progress, false);
        SetButtons(buttons);
        Present();
        Pump(() => _clicked != UiButton.None);
        return _clicked;
    }

    public WorkOutcome Run(Func<Action<long, long>, CancellationToken, Task> work, out Exception? error, string? heading = null,
        string? notes = null, bool showProgress = true)
    {
        if (notes != null) SetContent(heading ?? "", "", notes);
        else if (heading != null) SetWindowText(_heading, heading);
        _received = 0;
        _total = 0;
        _hasMessage = false;
        Show(_message, false);
        _hasProgress = showProgress;
        Show(_status, showProgress);
        Show(_progress, showProgress);
        SetButtons(UiButton.Cancel);
        EnableWindow(_buttons[UiButton.Cancel], true);
        if (showProgress) RefreshProgress();
        Present();
        using var cancel = new CancellationTokenSource();
        _cancel = cancel;
        var task = Task.Run(() => work(Report, cancel.Token));
        task.ContinueWith(_ => PostMessage(_hwnd, WM_APP, 0, 0), TaskScheduler.Default);
        Pump(() => task.IsCompleted);
        _cancel = null;
        error = task.Exception?.GetBaseException();
        if (task.IsCanceled || error is OperationCanceledException) return WorkOutcome.Cancelled;
        return error == null ? WorkOutcome.Completed : WorkOutcome.Failed;
    }

    public void Dispose()
    {
        DestroyWindow(_hwnd);
        DeleteObject(_font);
        DeleteObject(_headingFont);
        _active = null;
    }

    private void Report(long received, long total)
    {
        Interlocked.Exchange(ref _received, received);
        Interlocked.Exchange(ref _total, total);
        PostMessage(_hwnd, WM_APP, 0, 0);
    }

    private void RefreshProgress()
    {
        var received = Interlocked.Read(ref _received);
        var total = Interlocked.Read(ref _total);
        var done = total > 0 && received >= total;
        SetWindowText(_status, done ? _texts.Installing : _texts.Downloading(received, total));
        SendMessage(_progress, PBM_SETPOS, total > 0 ? (nint)(received * 1000 / total) : 0, 0);
        if (done) EnableWindow(_buttons[UiButton.Cancel], false);
    }

    private void SetContent(string heading, string message, string? notes)
    {
        SetWindowText(_heading, heading);
        SetWindowText(_message, message);
        _hasMessage = message.Length > 0;
        Show(_message, _hasMessage);
        _hasNotes = notes != null;
        if (notes != null)
        {
            SetWindowText(_notes, notes);
            SendMessage(_notes, EM_SETSEL, 0, 0);
        }
        Show(_notes, _hasNotes);
    }

    private void SetButtons(params UiButton[] buttons)
    {
        _visible = buttons;
        foreach (var (button, handle) in _buttons)
        {
            Show(handle, buttons.Contains(button));
            SendMessage(handle, BM_SETSTYLE, (nint)(buttons.Length > 0 && button == buttons[0] ? BS_DEFPUSHBUTTON : BS_PUSHBUTTON), 1);
        }
        Layout();
        if (buttons.Length > 0) SetFocus(_buttons[buttons[0]]);
    }

    private void Present()
    {
        var height = _hasNotes ? NotesClientHeight : CompactClientHeight;
        if (height != _clientHeight) PlaceOnMonitor(height);
        Layout();
        if (!IsWindowVisible(_hwnd))
        {
            ShowWindow(_hwnd, SW_SHOW);
            SetForegroundWindow(_hwnd);
        }
        if (_visible.Length > 0) SetFocus(_buttons[_visible[0]]);
    }

    private void Pump(Func<bool> done)
    {
        MSG message;
        while (!done() && GetMessage(&message, 0, 0, 0) > 0)
        {
            if (!IsDialogMessage(_hwnd, &message))
            {
                TranslateMessage(&message);
                DispatchMessage(&message);
            }
        }
    }

    private void OnCommand(int id)
    {
        if (id == IDOK)
        {
            if (_visible.Length > 0 && _cancel == null) _clicked = _visible[0];
            return;
        }
        if (id == IDCANCEL || id == (int)UiButton.Cancel)
        {
            OnClose();
            return;
        }
        var button = (UiButton)id;
        if (_cancel == null && _visible.Contains(button)) _clicked = button;
    }

    private void OnClose()
    {
        if (_cancel != null)
        {
            _cancel.Cancel();
            EnableWindow(_buttons[UiButton.Cancel], false);
            return;
        }
        _clicked = _visible.Contains(UiButton.Later) ? UiButton.Later : UiButton.Close;
    }

    private void Layout()
    {
        RECT client;
        GetClientRect(_hwnd, &client);
        var width = client.right;
        var height = client.bottom;
        var margin = Scale(20);
        var buttonHeight = Scale(32);
        var headingTop = Scale(16);
        var headingHeight = Scale(32);
        var buttonsTop = height - margin - buttonHeight;
        var bodyTop = headingTop + headingHeight + Scale(6);
        var bodyBottom = buttonsTop - Scale(16);

        MoveWindow(_heading, margin, headingTop, width - 2 * margin, headingHeight, true);
        if (_hasProgress)
        {
            var progressTop = bodyBottom - Scale(18);
            MoveWindow(_progress, margin, progressTop, width - 2 * margin, Scale(18), true);
            MoveWindow(_status, margin, progressTop - Scale(28), width - 2 * margin, Scale(22), true);
            bodyBottom = progressTop - Scale(40);
        }
        if (_hasMessage)
        {
            var messageHeight = _hasNotes ? Scale(44) : bodyBottom - bodyTop;
            MoveWindow(_message, margin, bodyTop, width - 2 * margin, messageHeight, true);
            bodyTop += messageHeight + Scale(8);
        }
        if (_hasNotes) MoveWindow(_notes, margin, bodyTop, width - 2 * margin, Math.Max(bodyBottom - bodyTop, Scale(40)), true);

        var right = width - margin;
        foreach (var button in _visible.Reverse())
        {
            var buttonWidth = Scale(button == UiButton.Download ? 180 : 112);
            right -= buttonWidth;
            MoveWindow(_buttons[button], right, buttonsTop, buttonWidth, buttonHeight, true);
            right -= Scale(8);
        }
    }

    private void PlaceOnMonitor(int clientHeight)
    {
        _clientHeight = clientHeight;
        var frame = new RECT { right = Scale(ClientWidth), bottom = Scale(clientHeight) };
        AdjustWindowRectExForDpi(&frame, WindowStyle, false, 0, _dpi);
        var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        GetMonitorInfo(MonitorFromWindow(_hwnd, 2), &info);
        var frameWidth = frame.right - frame.left;
        var frameHeight = frame.bottom - frame.top;
        var x = info.rcWork.left + (info.rcWork.right - info.rcWork.left - frameWidth) / 2;
        var y = info.rcWork.top + (info.rcWork.bottom - info.rcWork.top - frameHeight) / 2;
        SetWindowPos(_hwnd, 0, x, y, frameWidth, frameHeight, SWP_NOZORDER | SWP_NOACTIVATE);
        Layout();
    }

    private void ApplyFonts()
    {
        var metrics = new NONCLIENTMETRICSW { cbSize = (uint)sizeof(NONCLIENTMETRICSW) };
        SystemParametersInfoForDpi(0x0029, metrics.cbSize, &metrics, 0, _dpi);
        var message = metrics.lfMessageFont;
        var heading = message;
        heading.lfHeight = message.lfHeight * 4 / 3;
        heading.lfWeight = 600;
        var oldFont = _font;
        var oldHeading = _headingFont;
        _font = CreateFontIndirect(&message);
        _headingFont = CreateFontIndirect(&heading);
        foreach (var child in new[] { _message, _notes, _status }.Concat(_buttons.Values))
        {
            SendMessage(child, WM_SETFONT, _font, 1);
        }
        SendMessage(_heading, WM_SETFONT, _headingFont, 1);
        if (oldFont != 0) DeleteObject(oldFont);
        if (oldHeading != 0) DeleteObject(oldHeading);
    }

    private int Scale(int value) => (int)Math.Round(value * _dpi / 96.0);

    private nint Child(string className, uint style, uint exStyle, int id) =>
        CreateWindowEx(exStyle, className, "", WS_CHILD | style, 0, 0, 10, 10, _hwnd, id, GetModuleHandle(0), 0);

    private static void Show(nint handle, bool visible) => ShowWindow(handle, visible ? SW_SHOW : SW_HIDE);

    private string Label(UiButton button) => button switch
    {
        UiButton.Update => _texts.Update,
        UiButton.Later => _texts.Later,
        UiButton.Retry => _texts.Retry,
        UiButton.Download => _texts.OpenDownloads,
        UiButton.Close => _texts.Close,
        _ => _texts.Cancel
    };

    private static void Register(nint instance)
    {
        if (_registered) return;
        fixed (char* name = ClassName)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WindowProc,
                hInstance = instance,
                hCursor = LoadCursor(0, 32512),
                hbrBackground = COLOR_WINDOW + 1,
                lpszClassName = name
            };
            if (RegisterClassEx(&windowClass) == 0)
            {
                throw new InvalidOperationException("window class registration failed: " + Marshal.GetLastPInvokeError());
            }
        }
        _registered = true;
    }

    [UnmanagedCallersOnly]
    private static nint WindowProc(nint hwnd, uint message, nint wParam, nint lParam)
    {
        var window = _active;
        if (window == null || window._hwnd != hwnd) return DefWindowProc(hwnd, message, wParam, lParam);
        switch (message)
        {
            case WM_COMMAND:
                window.OnCommand((int)(wParam & 0xFFFF));
                return 0;
            case WM_CLOSE:
                window.OnClose();
                return 0;
            case WM_APP:
                if (window._cancel != null) window.RefreshProgress();
                return 0;
            case WM_CTLCOLORSTATIC:
                SetBkColor(wParam, GetSysColor(COLOR_WINDOW));
                return GetSysColorBrush(COLOR_WINDOW);
            case WM_DPICHANGED:
                window._dpi = (uint)(wParam & 0xFFFF);
                var suggested = (RECT*)lParam;
                SetWindowPos(hwnd, 0, suggested->left, suggested->top,
                    suggested->right - suggested->left, suggested->bottom - suggested->top,
                    SWP_NOZORDER | SWP_NOACTIVATE);
                window.ApplyFonts();
                window.Layout();
                return 0;
        }
        return DefWindowProc(hwnd, message, wParam, lParam);
    }
}

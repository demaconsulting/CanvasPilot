// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DemaConsulting.CanvasPilot.LoggingSubsystem;
using DemaConsulting.CanvasPilot.ProjectSubsystem;

namespace DemaConsulting.CanvasPilot.PreviewSubsystem;

/// <summary>
///     View model of the preview pane. It follows the file selected in the project explorer: whenever the
///     selection changes it cancels any render that is still running and renders the new file in the background,
///     and it renders again, after a short delay, when files in the project folder change on disk. A result of an
///     earlier render never replaces the result of a later one. It exposes the picture, the busy state, the error
///     (with its code and hint), and the notes of the render for its view.
/// </summary>
public sealed partial class PreviewPaneViewModel : ObservableObject, IRenderedImageSource, IRenderNoteSink, IDisposable
{
    /// <summary>
    ///     How long the pane waits after the last file system change before it renders again.
    /// </summary>
    public static readonly TimeSpan DefaultDebounce = TimeSpan.FromMilliseconds(400);

    /// <summary>
    ///     The zoom at which the picture is shown at its own size, in percent.
    /// </summary>
    public const int ActualSizePercent = 100;

    /// <summary>
    ///     The zoom steps, in percent, that the zoom commands move between, smallest first.
    /// </summary>
    public static readonly IReadOnlyList<int> ZoomSteps = [25, 50, 75, 100, 150, 200, 300, 400];

    /// <summary>
    ///     Draws the files.
    /// </summary>
    private readonly IImageRenderService _renderer;

    /// <summary>
    ///     The project explorer whose selection and folder the pane follows.
    /// </summary>
    private readonly ProjectExplorerViewModel _explorer;

    /// <summary>
    ///     Delays renders after file system changes so a burst of changes causes one render.
    /// </summary>
    private readonly IRefreshScheduler _scheduler;

    /// <summary>
    ///     How long to wait after a change before rendering again.
    /// </summary>
    private readonly TimeSpan _debounce;

    /// <summary>
    ///     Optional logger for diagnostics.
    /// </summary>
    private readonly RollingFileLogger? _logger;

    /// <summary>
    ///     The notes of the shown picture.
    /// </summary>
    private readonly ObservableCollection<RenderDiagnostic> _diagnostics = [];

    /// <summary>
    ///     Guards the watcher, the pending render, the cancellation source, and the generation, which file system
    ///     callbacks reach from other threads.
    /// </summary>
    private readonly Lock _syncRoot = new();

    /// <summary>
    ///     The watcher on the project folder, or null.
    /// </summary>
    private FileSystemWatcher? _watcher;

    /// <summary>
    ///     The render waiting for its delay, or null.
    /// </summary>
    private IDisposable? _pendingRender;

    /// <summary>
    ///     Cancels the render that is running, or null.
    /// </summary>
    private CancellationTokenSource? _renderCancellation;

    /// <summary>
    ///     Counts the renders started so far, so only the newest render may show its result.
    /// </summary>
    private int _generation;

    /// <summary>
    ///     Whether the view model has been disposed.
    /// </summary>
    private bool _disposed;

    /// <summary>
    ///     The task that completes when every render started so far has finished.
    /// </summary>
    private Task _renderCompletion = Task.CompletedTask;

    /// <summary>
    ///     Whether a render is running.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholder), nameof(StatusText))]
    private bool _isBusy;

    /// <summary>
    ///     Whether the list of notes is open.
    /// </summary>
    [ObservableProperty]
    private bool _areDiagnosticsExpanded;

    /// <summary>
    ///     The shown picture.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasImage), nameof(ShowPlaceholder), nameof(StatusText), nameof(ImageSizeText), nameof(FormatText), nameof(PageCount), nameof(HasPages), nameof(PageText), nameof(IsNextPagePossible))]
    private RenderedImage? _image;

    /// <summary>
    ///     How long the render of the shown picture took, in milliseconds, or null while no picture is shown.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RenderTimeText))]
    private long? _renderMilliseconds;

    /// <summary>
    ///     Why the selected file could not be drawn.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(HasError),
        nameof(ErrorTitle),
        nameof(ErrorMessage),
        nameof(ErrorHint),
        nameof(HasErrorHint),
        nameof(ShowPlaceholder),
        nameof(StatusText))]
    private RenderError? _error;

    /// <summary>
    ///     Whether the picture is scaled down to fit the pane instead of being shown at its size.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZoomLabel), nameof(IsZoomInPossible), nameof(IsZoomOutPossible), nameof(IsActualSize))]
    private bool _fitToWindow = true;

    /// <summary>
    ///     The zoom, in percent of the picture's own size, that applies while <see cref="FitToWindow" /> is off.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZoomLabel), nameof(IsZoomInPossible), nameof(IsZoomOutPossible), nameof(IsActualSize))]
    private int _zoomPercent = ActualSizePercent;

    /// <summary>
    ///     The zoom, in percent, at which the picture is shown while it is fitted to the pane. The view reports it,
    ///     because only the view knows the size of the pane.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZoomLabel), nameof(IsZoomInPossible), nameof(IsZoomOutPossible))]
    private int _fitPercent = ActualSizePercent;

    /// <summary>
    ///     The content shown over the picture, or null. It is a slot that the pane does not interpret: the view
    ///     lets the view locator pick the view of whatever the host assigns, and places that view exactly over the
    ///     picture, at the picture's own pixel size, scaled together with the picture.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOverlay))]
    private object? _overlay;

    /// <summary>
    ///     The content shown in the top bar of the pane, beside the fit option, or null. Like the overlay it is a
    ///     slot that the pane does not interpret, but it is not scaled with the picture, so the controls the host
    ///     puts there keep their size at every zoom.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasToolbar))]
    private object? _toolbar;

    /// <summary>
    ///     Whether the user may drag the shown picture out of the pane. The host turns it off while the pointer is
    ///     used for something else on the picture, such as drawing a mark.
    /// </summary>
    [ObservableProperty]
    private bool _isDragOutEnabled = true;

    /// <summary>
    ///     The command that the Copy image item of the menu on the stage runs, or null while the host gives none.
    ///     It is a slot that the pane does not interpret: the host puts its own copy command here, so the menu on the
    ///     picture and the host's menu run the very same command, are usable at the same times, and the pane does not
    ///     depend on the host. The view shows the item unusable while the slot is empty or the command cannot run.
    /// </summary>
    [ObservableProperty]
    private ICommand? _copyImageCommand;

    /// <summary>
    ///     The command that the Export as PNG item of the menu on the stage runs, or null while the host gives none.
    ///     Like <see cref="CopyImageCommand" /> it is a slot for the host's own command, which the view shows unusable
    ///     while the slot is empty or the command cannot run.
    /// </summary>
    [ObservableProperty]
    private ICommand? _exportPngCommand;

    /// <summary>
    ///     Whether the menu on the stage may open, by a right-click or from the keyboard. It is on by default; the host
    ///     turns it off while the pointer is used for something else on the picture, such as drawing a mark, because a
    ///     menu that opened during a stroke would take the pointer from the stroke.
    /// </summary>
    [ObservableProperty]
    private bool _isPictureMenuEnabled = true;

    /// <summary>
    ///     The file that is rendered or was last rendered, or null.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(FileName))]
    private string? _currentFile;

    /// <summary>
    ///     The page, slide, or sheet of the file that is shown or is being drawn, counted from 1. It is 1 for every file
    ///     that has no pages, and returns to 1 when another file is selected.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText), nameof(IsPreviousPagePossible), nameof(IsNextPagePossible))]
    private int _page = 1;
    /// <summary>
    ///     Initializes a new instance of the <see cref="PreviewPaneViewModel" /> class. It starts rendering as soon
    ///     as the explorer has a selected file.
    /// </summary>
    /// <param name="renderer">Draws the files.</param>
    /// <param name="explorer">The project explorer whose selection and folder the pane follows.</param>
    /// <param name="scheduler">Delays renders after file system changes.</param>
    /// <param name="debounce">How long to wait after a change before rendering; <see cref="DefaultDebounce" /> by default.</param>
    /// <param name="logger">Optional logger for diagnostics.</param>
    /// <param name="dragSource">
    ///     Prepares the shown picture for dragging it into other programs, or <see langword="null" /> when the
    ///     picture cannot be dragged out.
    /// </param>
    public PreviewPaneViewModel(
        IImageRenderService renderer,
        ProjectExplorerViewModel explorer,
        IRefreshScheduler scheduler,
        TimeSpan? debounce = null,
        RollingFileLogger? logger = null,
        ImageDragSource? dragSource = null)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(explorer);
        ArgumentNullException.ThrowIfNull(scheduler);

        _renderer = renderer;
        _explorer = explorer;
        _scheduler = scheduler;
        _debounce = debounce ?? DefaultDebounce;
        _logger = logger;
        DragSource = dragSource;
        Diagnostics = new ReadOnlyObservableCollection<RenderDiagnostic>(_diagnostics);
        _diagnostics.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasDiagnostics));
            OnPropertyChanged(nameof(DiagnosticsHeader));
            OnPropertyChanged(nameof(StatusText));
        };

        _explorer.PropertyChanged += OnExplorerPropertyChanged;
        RestartWatcher();
        if (_explorer.SelectedFile is not null)
        {
            StartRender(keepCurrent: false);
        }
    }

    /// <inheritdoc />
    public event EventHandler? CurrentImageChanged;

    /// <summary>
    ///     Gets what prepares the shown picture for dragging it into other programs, or <see langword="null" />
    ///     when the picture cannot be dragged out.
    /// </summary>
    public ImageDragSource? DragSource { get; }

    /// <summary>
    ///     Gets the notes of the shown picture, or of nothing when no picture is shown.
    /// </summary>
    public ReadOnlyObservableCollection<RenderDiagnostic> Diagnostics { get; }

    /// <inheritdoc />
    public RenderedImage? CurrentImage => Image;

    /// <inheritdoc />
    public string? ProjectFolder => _explorer.FolderPath;

    /// <summary>
    ///     Gets a task that completes when every render started so far has either applied its result or been
    ///     discarded because a newer render superseded it.
    /// </summary>
    public Task RenderCompletion => _renderCompletion;

    /// <summary>
    ///     Gets the zoom that is in effect, in percent of the picture's own size: the fitted zoom while the picture
    ///     is fitted to the pane, otherwise <see cref="ZoomPercent" />.
    /// </summary>
    public int EffectiveZoomPercent => FitToWindow ? FitPercent : ZoomPercent;

    /// <summary>
    ///     Gets the words for the zoom that is in effect, such as "90%".
    /// </summary>
    public string ZoomLabel => $"{EffectiveZoomPercent}%";

    /// <summary>
    ///     Gets a value indicating whether the picture is shown at its own size.
    /// </summary>
    public bool IsActualSize => !FitToWindow && ZoomPercent == ActualSizePercent;

    /// <summary>
    ///     Gets a value indicating whether a zoom step above the one in effect exists.
    /// </summary>
    public bool IsZoomInPossible => EffectiveZoomPercent < ZoomSteps[^1];

    /// <summary>
    ///     Gets a value indicating whether a zoom step below the one in effect exists.
    /// </summary>
    public bool IsZoomOutPossible => EffectiveZoomPercent > ZoomSteps[0];

    /// <summary>
    ///     Gets the number of pages, slides, or sheets of the shown file; 1 when the file has none or nothing is shown.
    /// </summary>
    public int PageCount => Image?.PageCount ?? 1;

    /// <summary>
    ///     Gets a value indicating whether the shown file has more than one page, so the page controls are offered.
    /// </summary>
    public bool HasPages => PageCount > 1;

    /// <summary>
    ///     Gets the words for the page that is shown, such as "Page 2 / 12".
    /// </summary>
    public string PageText => $"Page {Page} / {PageCount}";

    /// <summary>
    ///     Gets a value indicating whether a page before the one that is shown exists.
    /// </summary>
    public bool IsPreviousPagePossible => Page > 1;

    /// <summary>
    ///     Gets a value indicating whether a page after the one that is shown exists.
    /// </summary>
    public bool IsNextPagePossible => Page < PageCount;

    /// <summary>
    ///     Shows the page before the one that is shown, when there is one.
    /// </summary>
    [RelayCommand]
    public void PreviousPage()
    {
        ShowPage(Page - 1);
    }

    /// <summary>
    ///     Shows the page after the one that is shown, when there is one.
    /// </summary>
    [RelayCommand]
    public void NextPage()
    {
        ShowPage(Page + 1);
    }

    /// <summary>
    ///     Draws another page of the shown file, keeping the current picture on the stage until the new one is ready.
    /// </summary>
    /// <param name="page">The page, counted from 1; a page that does not exist changes nothing.</param>
    private void ShowPage(int page)
    {
        if (page < 1 || page > PageCount || page == Page)
        {
            return;
        }

        Page = page;
        StartRender(keepCurrent: true);
    }

    /// <summary>
    ///     Gets a value indicating whether a picture is shown.
    /// </summary>
    public bool HasImage => Image is not null;

    /// <summary>
    ///     Gets a value indicating whether content is assigned to the overlay slot.
    /// </summary>
    public bool HasOverlay => Overlay is not null;

    /// <summary>
    ///     Gets a value indicating whether content is assigned to the slot in the top bar.
    /// </summary>
    public bool HasToolbar => Toolbar is not null;

    /// <summary>
    ///     Gets a value indicating whether the render failed.
    /// </summary>
    public bool HasError => Error is not null;

    /// <summary>
    ///     Gets a value indicating whether the explanation that nothing is shown applies: no picture, no error, and
    ///     no render running.
    /// </summary>
    public bool ShowPlaceholder => !HasImage && !HasError && !IsBusy;

    /// <summary>
    ///     Gets the text of the explanation that nothing is shown.
    /// </summary>
    public string PlaceholderText => _explorer.HasProject ? "Select an image file to preview it." : "No project is open.";

    /// <summary>
    ///     Gets the code of the error, shown as its title, or an empty string.
    /// </summary>
    public string ErrorTitle => Error is { } error ? $"Render failed ({error.Code})" : string.Empty;

    /// <summary>
    ///     Gets the message of the error, or an empty string.
    /// </summary>
    public string ErrorMessage => Error?.Message ?? string.Empty;

    /// <summary>
    ///     Gets the hint of the error, or an empty string when there is none.
    /// </summary>
    public string ErrorHint => Error?.Hint is { Length: > 0 } hint ? $"Hint: {hint}" : string.Empty;

    /// <summary>
    ///     Gets a value indicating whether the error has a hint.
    /// </summary>
    public bool HasErrorHint => ErrorHint.Length > 0;

    /// <summary>
    ///     Gets a value indicating whether the shown picture has notes.
    /// </summary>
    public bool HasDiagnostics => _diagnostics.Count > 0;

    /// <summary>
    ///     Gets the heading of the list of notes, with their number.
    /// </summary>
    public string DiagnosticsHeader => _diagnostics.Count == 1 ? "1 note" : $"{_diagnostics.Count} notes";

    /// <summary>
    ///     Gets the name of the file that is rendered or was last rendered, or an empty string.
    /// </summary>
    public string FileName => CurrentFile is null ? string.Empty : Path.GetFileName(CurrentFile);

    /// <summary>
    ///     Gets the size of the shown picture in pixels, such as <c>900 × 500 px</c>, or an empty string when no picture is shown.
    /// </summary>
    public string ImageSizeText => Image is { } image ? $"{image.Width} \u00D7 {image.Height} px" : string.Empty;

    /// <summary>
    ///     Gets the format of the shown picture in capital letters, such as <c>SVG</c>, or an empty string when no picture is
    ///     shown.
    /// </summary>
    public string FormatText => Image?.Format.ToUpperInvariant() ?? string.Empty;

    /// <summary>
    ///     Gets the time the render of the shown picture took, such as <c>Rendered in 84 ms</c>, or an empty string when no
    ///     picture is shown.
    /// </summary>
    public string RenderTimeText => RenderMilliseconds is { } milliseconds ? $"Rendered in {milliseconds} ms" : string.Empty;

    /// <summary>
    ///     Gets the line shown in the status area: what is being rendered, the size and format of the picture and
    ///     the number of notes, or that the render failed.
    /// </summary>
    public string StatusText
    {
        get
        {
            var name = CurrentFile is null ? string.Empty : Path.GetFileName(CurrentFile);
            if (IsBusy)
            {
                return $"Rendering {name}...";
            }

            if (Image is { } image)
            {
                var text = $"{name}: {image.Width} x {image.Height} px, {image.Format}";
                return _diagnostics.Count > 0 ? $"{text}, {DiagnosticsHeader}" : text;
            }

            return Error is not null ? $"{name}: render failed" : string.Empty;
        }
    }

    /// <summary>
    ///     Decides whether a change of a file or folder inside the project folder should cause a new render. Changes
    ///     inside the hidden data folder and to the project file are not pictures or their dependencies.
    /// </summary>
    /// <param name="projectFolder">The full path of the project folder.</param>
    /// <param name="changedPath">The full path of the changed file or folder.</param>
    /// <returns><see langword="true" /> when the change can affect a rendered picture.</returns>
    public static bool IsRelevantChange(string projectFolder, string changedPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectFolder);
        ArgumentException.ThrowIfNullOrWhiteSpace(changedPath);

        var relative = Path.GetRelativePath(projectFolder, changedPath);
        if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            return true;
        }

        var firstSegment = relative.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar).Split(Path.DirectorySeparatorChar)[0];
        if (string.Equals(firstSegment, ProjectDocument.DataFolderName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var isRootFile = string.Equals(relative, firstSegment, StringComparison.Ordinal);
        return !(isRootFile && string.Equals(Path.GetExtension(relative), ProjectDocument.FileExtension, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Asks for a new render of the selected file after the debounce delay. Several requests in quick
    ///     succession cause one render. May be called from any thread; ignored while nothing is selected.
    /// </summary>
    public void RequestRerender()
    {
        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            _pendingRender?.Dispose();
            var generation = _generation;
            _pendingRender = _scheduler.Schedule(_debounce, () => RunScheduledRender(generation));
        }
    }

    /// <summary>
    ///     Prepares the shown picture for dragging it out of the pane: writes it as a PNG file in the drag folder.
    /// </summary>
    /// <returns>
    ///     The full path of the PNG file, or <see langword="null" /> when nothing may be dragged: no picture is shown,
    ///     dragging out is turned off (<see cref="IsDragOutEnabled" />), the pane has no drag source, or the file
    ///     could not be written.
    /// </returns>
    public string? PrepareDragFile()
    {
        if (!IsDragOutEnabled || DragSource is null || Image is not { } image)
        {
            return null;
        }

        return DragSource.Prepare(image);
    }

    /// <summary>
    ///     Records in the application log that dragging the picture out failed in the view.
    /// </summary>
    /// <param name="exception">The failure.</param>
    public void ReportDragProblem(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        Log(LogLevel.Warning, "Dragging the picture out of the preview failed.", exception);
    }

    /// <summary>
    ///     Stops watching, cancels any render, and discards any pending render. The view model cannot be used
    ///     afterwards.
    /// </summary>
    public void Dispose()
    {
        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _generation++;
            StopWatching();
            CancelRender();
        }

        _explorer.PropertyChanged -= OnExplorerPropertyChanged;
    }

    /// <summary>
    ///     Shows the picture at the next zoom step above the one in effect, up to 400 percent.
    /// </summary>
    [RelayCommand]
    public void ZoomIn()
    {
        var current = EffectiveZoomPercent;
        var next = ZoomSteps.Where(step => step > current).Select(step => (int?)step).FirstOrDefault();
        if (next is { } percent)
        {
            SetZoom(percent);
        }
    }

    /// <summary>
    ///     Shows the picture at the next zoom step below the one in effect, down to 25 percent.
    /// </summary>
    [RelayCommand]
    public void ZoomOut()
    {
        var current = EffectiveZoomPercent;
        var previous = ZoomSteps.Where(step => step < current).Select(step => (int?)step).LastOrDefault();
        if (previous is { } percent)
        {
            SetZoom(percent);
        }
    }

    /// <summary>
    ///     Shows the picture at its own size.
    /// </summary>
    [RelayCommand]
    public void ZoomActualSize()
    {
        SetZoom(ActualSizePercent);
    }

    /// <summary>
    ///     Fits the picture to the pane again.
    /// </summary>
    [RelayCommand]
    public void ZoomToFit()
    {
        FitToWindow = true;
    }

    /// <summary>
    ///     Shows the picture at a zoom, which is kept within the range of the zoom steps.
    /// </summary>
    /// <param name="percent">The zoom, in percent of the picture's own size.</param>
    private void SetZoom(int percent)
    {
        ZoomPercent = Math.Clamp(percent, ZoomSteps[0], ZoomSteps[^1]);
        FitToWindow = false;
    }

    /// <summary>
    ///     Raises <see cref="CurrentImageChanged" /> after the picture changed.
    /// </summary>
    /// <param name="value">The new picture.</param>
    partial void OnImageChanged(RenderedImage? value)
    {
        CurrentImageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    ///     Follows the explorer's project folder and selection.
    /// </summary>
    /// <param name="sender">The explorer.</param>
    /// <param name="e">The change details.</param>
    private void OnExplorerPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ProjectExplorerViewModel.FolderPath):
                // A different project: whatever was shown belongs to the old one. The selection change that
                // follows (or the absence of one) decides what to render next.
                RestartWatcher();
                Reset();
                OnPropertyChanged(nameof(PlaceholderText));
                break;

            case nameof(ProjectExplorerViewModel.SelectedItem):
                StartRender(keepCurrent: false);
                break;
        }
    }

    /// <summary>
    ///     Runs a render that was requested after a file system change, unless the pane was disposed or the
    ///     selection changed meanwhile (which already started a newer render).
    /// </summary>
    /// <param name="generation">The generation that was current when the render was requested.</param>
    private void RunScheduledRender(int generation)
    {
        lock (_syncRoot)
        {
            if (_disposed || generation != _generation)
            {
                return;
            }

            _pendingRender = null;
        }

        StartRender(keepCurrent: true);
    }

    /// <summary>
    ///     Cancels the running render and starts rendering the selected file, or clears the pane when no file is
    ///     selected. Must run on the thread that owns the view model's state.
    /// </summary>
    /// <param name="keepCurrent">
    ///     Whether to keep showing the current picture and error until the new result arrives, as for a render
    ///     caused by a file change.
    /// </param>
    private void StartRender(bool keepCurrent)
    {
        var file = _explorer.SelectedFile;
        var folder = _explorer.FolderPath;
        if (file is null || folder is null)
        {
            Reset();
            return;
        }

        CancellationToken token;
        int generation;
        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            _pendingRender?.Dispose();
            _pendingRender = null;
            CancelRender();
            generation = ++_generation;
            _renderCancellation = new CancellationTokenSource();
            token = _renderCancellation.Token;
        }

        if (!keepCurrent || !string.Equals(CurrentFile, file, StringComparison.Ordinal))
        {
            ClearResult();
            Page = 1;
        }

        CurrentFile = file;
        IsBusy = true;
        _renderCompletion = Task.WhenAll(_renderCompletion, RunRenderAsync(generation, file, folder, Page, token));
    }

    /// <summary>
    ///     Cancels the running render, discards the pending render, makes any result still to come stale, and
    ///     clears everything the pane shows.
    /// </summary>
    private void Reset()
    {
        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            _pendingRender?.Dispose();
            _pendingRender = null;
            CancelRender();
            _generation++;
        }

        ClearAll();
    }

    /// <summary>
    ///     Renders a file and shows the result unless a newer render was started meanwhile.
    /// </summary>
    /// <param name="generation">The generation of this render.</param>
    /// <param name="file">The file to render.</param>
    /// <param name="folder">The project folder.</param>
    /// <param name="page">The page to draw, counted from 1.</param>
    /// <param name="token">Cancels this render.</param>
    /// <returns>A task that completes when the result was applied or discarded.</returns>
    private async Task RunRenderAsync(int generation, string file, string folder, int page, CancellationToken token)
    {
        RenderResult result;
        var started = Stopwatch.GetTimestamp();
        try
        {
            result = await _renderer.RenderAsync(file, folder, new RenderSettings(Transparent: true, Page: page), token);
        }
        catch (OperationCanceledException)
        {
            result = RenderResult.Cancelled();
        }
        catch (Exception ex)
        {
            // The render service reports ordinary failures as results; anything else is a defect in it, which
            // must not leave the pane busy forever or take the application down.
            Log(LogLevel.Error, $"Rendering '{file}' failed unexpectedly.", ex);
            result = RenderResult.Failure(new RenderError(RenderErrorCodes.OperationFailed, ex.Message));
        }

        var elapsed = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        lock (_syncRoot)
        {
            if (_disposed || generation != _generation)
            {
                return;
            }
        }

        Apply(result, elapsed);
    }

    /// <summary>
    ///     Shows the result of the current render.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <param name="elapsedMilliseconds">How long the render took.</param>
    private void Apply(RenderResult result, long elapsedMilliseconds)
    {
        IsBusy = false;
        if (result.IsCancelled)
        {
            return;
        }

        if (result.Image is { } image)
        {
            ReplaceDiagnostics(image.Diagnostics);
            Error = null;
            RenderMilliseconds = elapsedMilliseconds;
            Page = image.Page;
            Image = image;
        }
        else
        {
            ReplaceDiagnostics([]);
            Image = null;
            RenderMilliseconds = null;
            Error = result.Error ?? new RenderError(RenderErrorCodes.OperationFailed, "The file could not be rendered.");
        }
    }

    /// <summary>
    ///     Cancels the running render and clears everything the pane shows.
    /// </summary>
    private void ClearAll()
    {
        CurrentFile = null;
        IsBusy = false;
        ClearResult();
    }

    /// <summary>
    ///     Clears the picture, the error, and the notes.
    /// </summary>
    private void ClearResult()
    {
        ReplaceDiagnostics([]);
        Image = null;
        RenderMilliseconds = null;
        Error = null;
    }

    /// <summary>
    ///     Replaces the notes with a new list.
    /// </summary>
    /// <param name="notes">The new notes.</param>
    private void ReplaceDiagnostics(IReadOnlyList<RenderDiagnostic> notes)
    {
        _diagnostics.Clear();
        foreach (var note in notes)
        {
            _diagnostics.Add(note);
        }
    }

    /// <inheritdoc />
    public void ShowNotes(string group, IReadOnlyList<RenderDiagnostic> notes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(group);
        ArgumentNullException.ThrowIfNull(notes);

        // Notes are about the shown picture; with none shown there is nothing for them to be about
        if (Image is null)
        {
            return;
        }

        // The earlier notes of the group go, in place, so the notes of the renderer and of other groups keep their order
        var prefix = group + "-";
        for (var index = _diagnostics.Count - 1; index >= 0; index--)
        {
            if (_diagnostics[index].Code.StartsWith(prefix, StringComparison.Ordinal))
            {
                _diagnostics.RemoveAt(index);
            }
        }

        foreach (var note in notes)
        {
            _diagnostics.Add(note);
        }

        // The user asked for these notes, so show them without making the user open the list
        if (notes.Count > 0)
        {
            AreDiagnosticsExpanded = true;
        }
    }

    /// <summary>
    ///     Cancels the running render, if any. The caller holds the lock.
    /// </summary>
    private void CancelRender()
    {
        _renderCancellation?.Cancel();
        _renderCancellation?.Dispose();
        _renderCancellation = null;
    }

    /// <summary>
    ///     Starts watching the explorer's project folder, and everything below it, replacing any earlier watcher.
    ///     A folder that cannot be watched is logged; the pane then renders only when the selection changes.
    /// </summary>
    private void RestartWatcher()
    {
        lock (_syncRoot)
        {
            StopWatching();
        }

        var folder = _explorer.FolderPath;
        if (folder is null)
        {
            return;
        }

        FileSystemWatcher? watcher = null;
        try
        {
            watcher = new FileSystemWatcher(folder)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
            };
            watcher.Created += OnFileSystemChanged;
            watcher.Deleted += OnFileSystemChanged;
            watcher.Changed += OnFileSystemChanged;
            watcher.Renamed += OnFileSystemChanged;
            watcher.Error += OnWatcherError;
            watcher.EnableRaisingEvents = true;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or PlatformNotSupportedException or UnauthorizedAccessException)
        {
            Log(LogLevel.Warning, $"The project folder '{folder}' cannot be watched for changes.", ex);
            watcher?.Dispose();
            return;
        }

        lock (_syncRoot)
        {
            if (_disposed)
            {
                watcher.Dispose();
                return;
            }

            _watcher = watcher;
        }
    }

    /// <summary>
    ///     Stops the watcher and discards the pending render. The caller holds the lock.
    /// </summary>
    private void StopWatching()
    {
        _pendingRender?.Dispose();
        _pendingRender = null;
        if (_watcher is null)
        {
            return;
        }

        _watcher.EnableRaisingEvents = false;
        _watcher.Dispose();
        _watcher = null;
    }

    /// <summary>
    ///     Requests a new render when a file or folder in the project folder changed and a file is selected.
    /// </summary>
    /// <param name="sender">The watcher.</param>
    /// <param name="e">The change.</param>
    private void OnFileSystemChanged(object sender, FileSystemEventArgs e)
    {
        var folder = _explorer.FolderPath;
        if (folder is null || _explorer.SelectedFile is null)
        {
            return;
        }

        if (IsRelevantChange(folder, e.FullPath) || (e is RenamedEventArgs renamed && IsRelevantChange(folder, renamed.OldFullPath)))
        {
            RequestRerender();
        }
    }

    /// <summary>
    ///     Requests a new render when the watcher lost track of changes.
    /// </summary>
    /// <param name="sender">The watcher.</param>
    /// <param name="e">The error.</param>
    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        Log(LogLevel.Warning, "The project folder watcher reported an error; rendering again.", e.GetException());
        if (_explorer.SelectedFile is not null)
        {
            RequestRerender();
        }
    }

    /// <summary>
    ///     Writes a diagnostic entry when a logger is available. Failing to log never blocks the pane.
    /// </summary>
    /// <param name="level">Severity of the event.</param>
    /// <param name="message">Event text.</param>
    /// <param name="exception">Optional failure context.</param>
    private void Log(LogLevel level, string message, Exception? exception = null)
    {
        try
        {
            _logger?.Log(level, message, exception);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: diagnostics must not make a file problem worse.
        }
    }
}

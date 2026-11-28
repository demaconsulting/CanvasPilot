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

using DemaConsulting.CanvasPilot.AgentSubsystem;
using DemaConsulting.CanvasPilot.AnnotationSubsystem;
using DemaConsulting.CanvasPilot.ChatSubsystem;
using DemaConsulting.CanvasPilot.ComposerSubsystem;
using DemaConsulting.CanvasPilot.PayloadSubsystem;
using DemaConsulting.CanvasPilot.ProjectSubsystem;
using DemaConsulting.CanvasPilot.SpeechSubsystem;
using NSubstitute;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     Unit tests for the part of <see cref="ChatPanelViewModel" /> that reads the copilot's replies aloud: the replies of
///     a live turn reach the speaker, restored history, tool rows, notices, and the usage line do not, and the speech stops
///     when the user talks, sends, stops the turn, or closes the project. The panel, the composer, and the history store
///     are the real units over temporary folders; the copilot is a controlled fake and the reply speaker a fake that plays
///     nothing.
/// </summary>
public sealed class ChatPanelSpokenRepliesTests : IDisposable
{
    /// <summary>
    ///     How long a test waits for a turn that should end.
    /// </summary>
    private static readonly TimeSpan TurnTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     Temporary folder that holds the projects and the history.
    /// </summary>
    private readonly string _root = Directory.CreateTempSubdirectory("canvaspilot-chat-spoken-tests-").FullName;

    /// <summary>
    ///     The store that keeps the history of the tests.
    /// </summary>
    private readonly ChatHistoryStore _store;

    /// <summary>
    ///     The reply speaker, which records what it is given.
    /// </summary>
    private readonly FakeReplySpeaker _speaker = new() { IsEnabled = true };

    /// <summary>
    ///     The copilot, which answers when the test says so.
    /// </summary>
    private readonly ControlledAgentService _agent = new();

    /// <summary>
    ///     The project service, which says which project is open.
    /// </summary>
    private readonly IProjectService _projects = Substitute.For<IProjectService>();

    /// <summary>
    ///     The composer of the message.
    /// </summary>
    private readonly ComposerViewModel _composer;

    /// <summary>
    ///     The annotation layer.
    /// </summary>
    private readonly AnnotationOverlayViewModel _annotation;

    /// <summary>
    ///     The registry of the marks.
    /// </summary>
    private readonly MarkRegistry _marks = new();

    /// <summary>
    ///     The chat panel under test, made by <see cref="CreatePanel" />.
    /// </summary>
    private ChatPanelViewModel? _panel;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ChatPanelSpokenRepliesTests" /> class.
    /// </summary>
    public ChatPanelSpokenRepliesTests()
    {
        _store = new ChatHistoryStore(Path.Combine(_root, "local", "history"));
        _composer = new ComposerViewModel(new TextPayloadBuilder(), _marks, new FakeDictationService());
        _annotation = new AnnotationOverlayViewModel(_marks, new FakeRenderedImageSource(), _ => { });
    }

    /// <summary>
    ///     Gets the panel under test.
    /// </summary>
    private ChatPanelViewModel Panel => _panel ?? throw new InvalidOperationException("No panel was made.");

    /// <inheritdoc />
    public void Dispose()
    {
        _panel?.Dispose();
        _annotation.Dispose();
        _composer.Dispose();
        _agent.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the reply of a live turn is given to the speaker sentence by sentence, as words.
    /// </summary>
    [Fact]
    public async Task ChatPanelViewModel_SpokenReplies_StreamedReply_IsGivenToTheSpeaker()
    {
        // Arrange: a panel in an open project with spoken replies on
        CreatePanel(OpenProject("Demo"));

        // Act: the copilot answers in two pieces
        await SendAsync("Draw a box");
        _agent.Emit(new AgentEvent.TextDelta("I drew a **box**. "), new AgentEvent.TextDelta("It is blue."), new AgentEvent.Completed());
        await WaitForTurnAsync();

        // Assert: both sentences, as words
        Assert.Equal(["I drew a box.", "It is blue."], _speaker.Spoken);
    }

    /// <summary>
    ///     Test that the replies restored from the history of a project are never read aloud.
    /// </summary>
    [Fact]
    public void ChatPanelViewModel_SpokenReplies_RestoredHistory_IsNotSpoken()
    {
        // Arrange: a saved conversation with a reply
        var project = NewProject("Demo");
        _store.Save(
            project,
            [
                new ChatHistoryRow { Kind = ChatHistoryRowKind.User, Utc = DateTimeOffset.UnixEpoch, Text = "Hello" },
                new ChatHistoryRow { Kind = ChatHistoryRowKind.Assistant, Utc = DateTimeOffset.UnixEpoch, Text = "A saved reply.", Reply = ChatHistoryReplyState.Completed },
            ]);
        CreatePanel(project: null);

        // Act: open the project, which shows the saved reply
        Open(project);

        // Assert: the reply is shown but was not spoken
        Assert.Contains(Panel.Transcript, row => row is AssistantReplyViewModel);
        Assert.Empty(_speaker.Spoken);
    }

    /// <summary>
    ///     Test that tool rows, notices, and the usage line are not read aloud, only the words of the replies.
    /// </summary>
    [Fact]
    public async Task ChatPanelViewModel_SpokenReplies_ToolRowsNoticesAndUsage_AreNotSpoken()
    {
        // Arrange: a panel in an open project with spoken replies on
        CreatePanel(OpenProject("Demo"));

        // Act: a turn with a reply, a tool, a second reply, and the usage, then a turn that fails with a notice
        await SendAsync("Draw a box");
        _agent.Emit(
            new AgentEvent.TextDelta("Writing the file."),
            new AgentEvent.ToolStarted("c1", "project_write", "path=box.svg"),
            new AgentEvent.FileWritten("box.svg", Replaced: false),
            new AgentEvent.ToolFinished("c1", "project_write", true, "File 'box.svg' created.", false),
            new AgentEvent.TextDelta("Done."),
            new AgentEvent.Usage(100, 20, 0, 1, "model"),
            new AgentEvent.Completed());
        await WaitForTurnAsync();
        await SendAsync("Again");
        _agent.Emit(new AgentEvent.Failed(AgentFailureKind.ModelNotFound, "The model was not found."));
        await WaitForTurnAsync();

        // Assert: only the two replies were spoken, though the tool row, the usage line, and the notice are shown
        Assert.Equal(["Writing the file.", "Done."], _speaker.Spoken);
        Assert.Contains(Panel.Transcript, row => row is ToolActivityRowViewModel);
        Assert.Contains(Panel.Transcript, row => row is NoticeRowViewModel);
        Assert.Contains(Panel.Transcript, row => row is AssistantReplyViewModel { HasUsageCaption: true });
    }

    /// <summary>
    ///     Test that starting to talk stops the speech.
    /// </summary>
    [Fact]
    public async Task ChatPanelViewModel_SpokenReplies_PushToTalk_StopsSpeech()
    {
        // Arrange: a panel in an open project while speech plays
        CreatePanel(OpenProject("Demo"));
        _speaker.SetSpeaking(true);

        // Act: the user starts to talk
        await Panel.BeginPushToTalkAsync();
        await Panel.EndPushToTalkAsync();

        // Assert: the speech was stopped
        Assert.True(_speaker.Stops >= 1);
        Assert.False(_speaker.IsSpeaking);
    }

    /// <summary>
    ///     Test that sending a new message stops the speech of the last answer, and the new answer is spoken.
    /// </summary>
    [Fact]
    public async Task ChatPanelViewModel_SpokenReplies_SendMessage_StopsSpeech()
    {
        // Arrange: an answer that is being spoken
        CreatePanel(OpenProject("Demo"));
        await SendAsync("Draw a box");
        _agent.Emit(new AgentEvent.TextDelta("First answer."), new AgentEvent.Completed());
        await WaitForTurnAsync();
        _speaker.SetSpeaking(true);
        var stopsBefore = _speaker.Stops;

        // Act: send another message, which is answered
        await SendAsync("Make it red");
        _agent.Emit(new AgentEvent.TextDelta("Second answer."), new AgentEvent.Completed());
        await WaitForTurnAsync();

        // Assert: the speech was stopped by the send, and both answers were spoken
        Assert.True(_speaker.Stops > stopsBefore);
        Assert.Equal(["First answer.", "Second answer."], _speaker.Spoken);
    }

    /// <summary>
    ///     Test that stopping the turn stops the speech, and the rest of the turn is not spoken.
    /// </summary>
    [Fact]
    public async Task ChatPanelViewModel_SpokenReplies_StopTurn_StopsSpeech()
    {
        // Arrange: a turn whose first sentence was spoken
        CreatePanel(OpenProject("Demo"));
        await SendAsync("Draw a box");
        _agent.Emit(new AgentEvent.TextDelta("First sentence. Still going"));
        await WaitUntilAsync(() => _speaker.Spoken.Count == 1);

        // Act: stop the turn
        Panel.Stop();
        await WaitForTurnAsync();

        // Assert: the speech was stopped and the unfinished sentence was not spoken
        Assert.True(_speaker.Stops >= 1);
        Assert.Equal(["First sentence."], _speaker.Spoken);
    }

    /// <summary>
    ///     Test that closing the project stops the speech.
    /// </summary>
    [Fact]
    public void ChatPanelViewModel_SpokenReplies_ProjectClosed_StopsSpeech()
    {
        // Arrange: a panel in an open project while speech plays
        CreatePanel(OpenProject("Demo"));
        _speaker.SetSpeaking(true);

        // Act: close the project
        Open(null);

        // Assert: the speech was stopped
        Assert.Equal(1, _speaker.Stops);
        Assert.False(_speaker.IsSpeaking);
    }

    /// <summary>
    ///     Test that disposing the panel, as the application does when it closes, stops the speech.
    /// </summary>
    [Fact]
    public void ChatPanelViewModel_SpokenReplies_Dispose_StopsSpeech()
    {
        // Arrange: a panel while speech plays
        CreatePanel(OpenProject("Demo"));
        _speaker.SetSpeaking(true);

        // Act: dispose the panel
        Panel.Dispose();

        // Assert: the speech was stopped
        Assert.True(_speaker.Stops >= 1);
        Assert.False(_speaker.IsSpeaking);
    }

    /// <summary>
    ///     Test that a panel without a reply speaker has no speaker button, and that a panel without a copilot hides it.
    /// </summary>
    [Fact]
    public void ChatPanelViewModel_SpokenReplies_NoSpeaker_HasNoSpokenReplies()
    {
        // Arrange: a panel without a speaker and one without a copilot
        using var withoutSpeaker = new ChatPanelViewModel(_composer, _marks, _annotation, Substitute.For<IMarkImageComposer>(), agent: _agent);
        using var withoutCopilot = new ChatPanelViewModel(_composer, _marks, _annotation, Substitute.For<IMarkImageComposer>(), replySpeaker: new FakeReplySpeaker());

        // Act / Assert: neither shows the speaker button
        Assert.Null(withoutSpeaker.SpokenReplies);
        Assert.False(withoutSpeaker.HasSpokenReplies);
        Assert.NotNull(withoutCopilot.SpokenReplies);
        Assert.False(withoutCopilot.HasSpokenReplies);
    }

    /// <summary>
    ///     Test that asking for the Speech settings from the notice of the spoken replies is passed on by the panel.
    /// </summary>
    [Fact]
    public void ChatPanelViewModel_SpokenReplies_SpeechSetup_RaisesOpenSpeechSettingsRequested()
    {
        // Arrange: a panel whose speaker has no model, after the user tried to turn it on
        _speaker.IsEnabled = false;
        _speaker.Availability = new SpokenReplyAvailability(SpokenReplyAvailabilityReason.NoModelChosen, "Choose a model.");
        CreatePanel(OpenProject("Demo"));
        var requests = 0;
        Panel.OpenSpeechSettingsRequested += (_, _) => requests++;
        Panel.SpokenReplies!.IsOn = true;

        // Act: open the Speech settings from the notice
        Panel.SpokenReplies.OpenSpeechSettingsCommand.Execute(null);

        // Assert: the panel asked for them once
        Assert.True(Panel.HasSpokenReplies);
        Assert.Equal(1, requests);
    }

    /// <summary>
    ///     Makes the panel with the speaker, the copilot, the history store, and the project service.
    /// </summary>
    /// <param name="project">The project that is open, or <see langword="null" /> for none.</param>
    private void CreatePanel(ProjectInfo? project)
    {
        _projects.Current.Returns(project);
        _composer.SetProject(project?.FolderPath);
        _panel = new ChatPanelViewModel(
            _composer,
            _marks,
            _annotation,
            Substitute.For<IMarkImageComposer>(),
            agent: _agent,
            clock: new ManualTimeProvider(),
            history: _store,
            projects: _projects,
            replySpeaker: _speaker);
    }

    /// <summary>
    ///     Makes a project and returns it, so that the panel is made with it open.
    /// </summary>
    /// <param name="name">The name of the project.</param>
    /// <returns>The project.</returns>
    private ProjectInfo OpenProject(string name) => NewProject(name);

    /// <summary>
    ///     Opens a project, or closes the open one, as the shell does.
    /// </summary>
    /// <param name="project">The project, or <see langword="null" /> to close.</param>
    private void Open(ProjectInfo? project)
    {
        _projects.Current.Returns(project);
        _composer.SetProject(project?.FolderPath);
    }

    /// <summary>
    ///     Makes a project in a folder of its own that exists and is empty.
    /// </summary>
    /// <param name="name">The name of the project.</param>
    /// <returns>The project.</returns>
    private ProjectInfo NewProject(string name)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "projects", name)).FullName;
        return new ProjectInfo(name, folder, Path.Combine(folder, name + ProjectDocument.FileExtension), new ProjectDocument { Name = name });
    }

    /// <summary>
    ///     Writes a message and sends it.
    /// </summary>
    /// <param name="text">The words.</param>
    /// <returns>A task that completes when the message was sent.</returns>
    private async Task SendAsync(string text)
    {
        _composer.InsertTyped(text);
        await Panel.SendCommand.ExecuteAsync(null).WaitAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Waits until the latest turn has ended.
    /// </summary>
    /// <returns>A task that completes when it has.</returns>
    private Task WaitForTurnAsync() => Panel.WaitForTurnAsync().WaitAsync(TurnTimeout, TestContext.Current.CancellationToken);

    /// <summary>
    ///     Waits until a condition holds.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <returns>A task that completes when it holds.</returns>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TurnTimeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition did not hold in time.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    ///     A builder of sent messages whose payload is a real payload with the text of the message, as the copilot needs.
    /// </summary>
    private sealed class TextPayloadBuilder : IMessageBuilder
    {
        /// <inheritdoc />
        public Task<SentMessage> BuildAsync(
            ComposerSnapshot message,
            IReadOnlyList<Mark> marks,
            IReadOnlyList<StagedAttachment> attachments,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new SentMessage(message, marks, attachments, ChatTestPayloads.OfText(message.FlatText), FakeMessageBuilder.Now));
    }
}

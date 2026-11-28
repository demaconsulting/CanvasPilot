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

using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using DemaConsulting.CanvasPilot.ChatSubsystem;
using DemaConsulting.CanvasPilot.SpeechSubsystem;

namespace DemaConsulting.CanvasPilot.UiTests;

/// <summary>
///     Headless UI tests of the speaker button of the chat panel: where it is, what it is called and what state it tells
///     screen readers, that the keyboard works it, that it becomes Stop while speech plays, and the notice of what to set
///     up. The panel and its view are the real ones in a window; the reply speaker is a scripted fake that plays nothing.
/// </summary>
public sealed class ChatPanelSpokenRepliesViewTests
{
    /// <summary>
    ///     Test that the speaker button sits right beside the talk button and its key, is shown with a copilot, can take
    ///     the keyboard focus, has a name and a tooltip, is large enough to hit, and tells screen readers that it is off.
    /// </summary>
    [AvaloniaFact]
    public void ChatPanelView_SpeakerButton_IsBesideTheTalkButtonWithNameTooltipAndToggleState()
    {
        // Arrange: a panel with a copilot and a reply speaker
        using var agent = new ScriptedAgentService();
        using var harness = new ChatHarness(agent: agent, replySpeaker: new ScriptedReplySpeaker());

        // Act: find the buttons
        var speaker = harness.Find<ToggleButton>("ChatSpeakRepliesButton");
        var talk = harness.TalkButton;

        // Assert: shown in the same row, in the column after the key of the talk button, before the hint and Send
        Assert.True(speaker.IsEffectivelyVisible);
        Assert.Same(talk.Parent, speaker.Parent);
        Assert.Equal(Grid.GetColumn(talk) + 2, Grid.GetColumn(speaker));
        Assert.True(Grid.GetColumn(speaker) < Grid.GetColumn(harness.SendButton));

        // Assert: focusable, named, with a tooltip, at least 28 by 28, and off for screen readers
        Assert.True(speaker.Focusable);
        Assert.Equal(SpokenRepliesViewModel.ToggleName, AutomationProperties.GetName(speaker));
        Assert.Equal(SpokenRepliesViewModel.OffToolTip, ToolTip.GetTip(speaker));
        Assert.True(speaker.Bounds.Width >= 28 && speaker.Bounds.Height >= 28);
        Assert.Equal(ToggleState.Off, ToggleStateOf(speaker));
    }

    /// <summary>
    ///     Test that the space key on the focused speaker button turns spoken replies on and off, and that the state that
    ///     screen readers hear and the tooltip follow.
    /// </summary>
    [AvaloniaFact]
    public void ChatPanelView_SpeakerButton_SpaceKeyOnTheFocusedButton_TurnsSpokenRepliesOnAndOff()
    {
        // Arrange: a panel with a copilot and a reply speaker that can read aloud, with the speaker button focused
        using var agent = new ScriptedAgentService();
        var replySpeaker = new ScriptedReplySpeaker();
        using var harness = new ChatHarness(agent: agent, replySpeaker: replySpeaker);
        var speaker = harness.Find<ToggleButton>("ChatSpeakRepliesButton");
        speaker.Focus(NavigationMethod.Tab);
        harness.Layout();

        // Act: press and release the space key
        PressSpace(harness);

        // Assert: on, remembered, and on for screen readers
        Assert.True(harness.Chat.SpokenReplies!.IsOn);
        Assert.True(replySpeaker.IsEnabled);
        Assert.Equal(ToggleState.On, ToggleStateOf(speaker));
        Assert.Equal(SpokenRepliesViewModel.OnToolTip, ToolTip.GetTip(speaker));

        // Act: press it again
        PressSpace(harness);

        // Assert: off again
        Assert.False(harness.Chat.SpokenReplies.IsOn);
        Assert.False(replySpeaker.IsEnabled);
        Assert.Equal(ToggleState.Off, ToggleStateOf(speaker));
    }

    /// <summary>
    ///     Test that the speaker button becomes a Stop button, by name, tooltip, and icon, while speech plays, that a click
    ///     stops the speech, and that it returns to the toggle, still on.
    /// </summary>
    [AvaloniaFact]
    public void ChatPanelView_SpeakerButton_WhileSpeaking_BecomesStopAndAClickStops()
    {
        // Arrange: spoken replies that are on, while speech plays
        using var agent = new ScriptedAgentService();
        var replySpeaker = new ScriptedReplySpeaker();
        using var harness = new ChatHarness(agent: agent, replySpeaker: replySpeaker);
        var speaker = harness.Find<ToggleButton>("ChatSpeakRepliesButton");
        harness.Chat.SpokenReplies!.IsOn = true;
        replySpeaker.SetSpeaking(true);
        harness.Layout();

        // Assert: the button says Stop and shows the stop icon
        Assert.Equal(SpokenRepliesViewModel.StopName, AutomationProperties.GetName(speaker));
        Assert.Equal(SpokenRepliesViewModel.StopName, ToolTip.GetTip(speaker));
        Assert.True(harness.Chat.SpokenReplies.ShowStopIcon);

        // Act: click it
        SettingsUiHelpers.Click(harness.Window, speaker);
        Assert.True(harness.WaitFor(() => AutomationProperties.GetName(speaker) == SpokenRepliesViewModel.ToggleName));

        // Assert: the speech stopped and the button is the toggle again, still on
        Assert.Equal(1, replySpeaker.Stops);
        Assert.False(replySpeaker.IsSpeaking);
        Assert.True(speaker.IsChecked);
        Assert.True(harness.Chat.SpokenReplies.IsOn);
        Assert.Equal(SpokenRepliesViewModel.OnToolTip, ToolTip.GetTip(speaker));
    }

    /// <summary>
    ///     Test that turning the speaker button on without what spoken replies need leaves it off and shows a notice that
    ///     says what to set up, with a button that asks for the Speech settings and a named close button.
    /// </summary>
    [AvaloniaFact]
    public void ChatPanelView_SpeakerButton_Unavailable_ShowsWhatToSetUpWithOpenSpeechSettings()
    {
        // Arrange: a reply speaker without a text-to-speech model
        using var agent = new ScriptedAgentService();
        var replySpeaker = new ScriptedReplySpeaker
        {
            Availability = new SpokenReplyAvailability(
                SpokenReplyAvailabilityReason.NoModelChosen,
                "No text-to-speech model is chosen. Choose and download one on the Speech page of the settings."),
        };
        using var harness = new ChatHarness(agent: agent, replySpeaker: replySpeaker);
        var requests = 0;
        harness.Chat.OpenSpeechSettingsRequested += (_, _) => requests++;
        var speaker = harness.Find<ToggleButton>("ChatSpeakRepliesButton");
        var notice = harness.Find<Border>("ChatSpeechSetupNotice");
        Assert.False(notice.IsEffectivelyVisible);

        // Act: click the speaker button
        SettingsUiHelpers.Click(harness.Window, speaker);
        Assert.True(harness.WaitFor(() => notice.IsEffectivelyVisible));

        // Assert: the button stayed off, and the notice says what to set up, with its buttons
        Assert.False(speaker.IsChecked);
        Assert.Contains("Speech page", harness.Find<SelectableTextBlock>("ChatSpeechSetupMessage").Text, StringComparison.Ordinal);
        Assert.Equal("Close", AutomationProperties.GetName(harness.Find<Button>("ChatSpeechSetupDismissButton")));
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(notice));

        // Act: choose Open Speech settings
        SettingsUiHelpers.Click(harness.Window, harness.Find<Button>("ChatSpeechSetupOpenSettingsButton"));
        Assert.True(harness.WaitFor(() => !notice.IsEffectivelyVisible));

        // Assert: the panel asked for the Speech settings once
        Assert.Equal(1, requests);
    }

    /// <summary>
    ///     Test that the speaker button is hidden when the panel has no reply speaker or no copilot.
    /// </summary>
    [AvaloniaFact]
    public void ChatPanelView_SpeakerButton_NoSpeaker_IsHidden()
    {
        // Arrange: a panel with a copilot and no speaker, and a panel with a speaker and no copilot
        using var agent = new ScriptedAgentService();
        using var noSpeaker = new ChatHarness(agent: agent);
        using var noCopilot = new ChatHarness(replySpeaker: new ScriptedReplySpeaker());

        // Act: find their speaker buttons
        var first = noSpeaker.Find<ToggleButton>("ChatSpeakRepliesButton");
        var second = noCopilot.Find<ToggleButton>("ChatSpeakRepliesButton");

        // Assert: neither is shown
        Assert.False(first.IsEffectivelyVisible);
        Assert.False(second.IsEffectivelyVisible);
    }

    /// <summary>
    ///     Reads the toggle state that a screen reader hears from a toggle button.
    /// </summary>
    /// <param name="button">The button.</param>
    /// <returns>The state.</returns>
    private static ToggleState ToggleStateOf(ToggleButton button)
    {
        var peer = ControlAutomationPeer.CreatePeerForElement(button);
        return Assert.IsAssignableFrom<IToggleProvider>(peer).ToggleState;
    }

    /// <summary>
    ///     Presses and releases the space key on the focused control, as the keyboard does.
    /// </summary>
    /// <param name="harness">The harness.</param>
    private static void PressSpace(ChatHarness harness)
    {
        harness.Window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        harness.Window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        harness.Layout();
    }
}

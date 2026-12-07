## AppShell

### Verification Approach

The `AppShell` subsystem is verified by integration tests defined in `AppShellSubsystemTests.cs`. The tests build the
application with the real `ApplicationComposition` over a real `ProjectService`, `RecentProjects`, `SettingsService`,
`RollingFileLogger`, and `ProjectExplorerViewModel` on temporary folders, and drive the real `MainWindowShell` and
`ProjectWorkspaceViewModel` commands. The only substitutes are a hand-written `FakeDialogService`, which plays the user
at each dialog because a real window and platform pickers are not part of these tests, and `FakeRefreshScheduler`, so no
test waits for a delay. The tests of the AI copilot also use a scripted chat model, a stand-in Ollama probe, and the
processes, files, and environment of a fake machine, so that nothing of the computer of the person who runs them is
started or read. The views themselves are verified by the headless UI tests described in the unit verification
documents. The behavior that needs no composition to show (the talk key and the chord that starts it, Help ▸ Open Log
Folder with a fake launcher, the window buttons and the full-screen rule, the time of the last save in the status bar,
and the talk key in the hints) is verified in the unit and the headless UI tests of `MainWindowShell`, `StatusBar`, and
`Welcome`; the subsystem tests check that the composition joins the units so that the talk key reaches the chat panel.
The style kits are read in the background when the application is composed; a test that opens the settings dialog waits
for that first read before it opens the dialog, so the Style Kits page is loaded over the kits that were read and the
test does not depend on how fast the computer reads its files.

### Test Environment

N/A - standard test environment. Tests use temporary local folders and real file I/O; no network, external
services, or display are required.

### Acceptance Criteria

- All subsystem tests pass with zero failures.
- Composing the application twice over the same folders shows the first run's stored settings and remembered
  project in the second run, and the log records each start and stop.
- A project created through the shell is titled in the window, listed in the explorer, saved, closed, and reopened
  from the Recent Projects menu with its files.
- Renaming and deleting the selected file through the workspace changes the project folder and the explorer list.
- Choices made in the settings dialog opened from the shell are stored and in effect in the next run, and the
  dialog hosts the AI Provider page followed by the Speech page, the Style Kits page, and the Appearance page.
- The About dialog opened from the composed shell shows the application name, a version, and the six libraries.
- The composer of the message created by the composition works in the folder of the project that is open, and has no
  project and no draft once the project is closed.
- The layer for marks is the overlay of the preview pane with its tool bar in the toolbar slot of the stage, and it can
  make marks only while a project is open.
- The chat panel of the composition works with the composition's composer, can be used only while a project is open,
  keeps the message that was sent in its transcript, and has an empty transcript once the project is closed.
- The chat panel is the chat content of the workspace (shown only while a project is open), the push-to-talk target
  of the shell, and has the window's dialog service as its launcher of the payload inspector.
- The composition has the catalog of style kits with the kits that come with the program, the picker of the style, the
  two style tool descriptors, and an exporter that asks for sizes; a new project of the composed shell has the default
  kit of the user as its style, and the title bar shows the picker while a project is open.
- The Style Kits item of the composed shell shows a window over the catalog of the application, which lists the kits
  that come with the program and with which a kit of the user can be made in the folder of the user of the composition.
- Check Against Style on the composed shell checks the picture that is shown against the kit of the project, shows the
  result among the notes of the preview with the list open, tells the user when the project has no style, and the notes
  are gone when another picture is drawn.
- A composition given the folder for the local data builds the AI copilot and gives the AI Provider page a Check
  connection that asks the copilot's readiness check (over a stand-in Ollama server and a fake machine); a composition
  without the folder has no copilot and no check.
- The chat panel's request for the settings opens the settings dialog of the shell; a change of the AI provider settings
  makes the panel check the provider again (the banner follows), and a change of other settings does not.
- A file that the copilot writes while it answers is listed and selected in the explorer, and the preview draws it.
- Disposing the composition disposes the copilot and its factory once, and the settings are no longer looked at.
- A stock window and the text on it take the pane surface and the primary text color of the theme variant that is
  asked for, and the system accent is the brand accent, in the dark and in the light variant.
- A change of the theme choice in the settings of the application composed for a running application changes the theme
  variant of the open main window, to dark, to light, and back to the system.
- Walking through a window with the Tab key shows the focus ring on the control that has the focus and on no other.
- An icon in a stock button is 16 by 16 and has the primary text color of the theme variant that is asked for.
- The published folder holds the notice of the third-party icons (checked in the build of the installer).
- The main window has a title bar that holds the menu, the project name, and the provider pill, opens at the design
  size, and keeps its size, place, state, and column widths for the next window; the layout is fitted to the screens
  and never crops the stage below 360 pixels.
- The status bar is always shown and reports the picture that is shown, rendering, and failure in words, and, while a
  project is open, when the project file was saved (only once it has been) and the talk key that is in effect.
- The talk key is F9 until the user chooses another on the Speech page; the window, the status bar, the welcome screen,
  and the chat panel name the key that works, and the talk key of the composed shell reaches the chat panel.
- In the composed application, a voice stored by an earlier version that the running version no longer offers makes the
  speaker button say once that the model was replaced, clears the stored voice, and the notice opens the settings at the
  Speech page (`AppShellSubsystem_ComposeApplication_ReplacedVoice_NoticeLeadsToTheSpeechPage`).
- The menu of the picture on the stage of the composed application runs the very Copy Image and Export as PNG commands
  of the Image menu, which are usable with a picture shown and copy the shown picture; the menu and dragging out are off
  while each marking tool is chosen and on again with none. In the composed window the menu opens on a right-click of
  the picture and with Shift+F10 on the focused stage, its items reach the exporter of the Image menu once each, and it
  stays closed while the rectangle tool is chosen; with the drawing layer focused while the tool is chosen and the tool
  then put away, the layer keeps the focus and Shift+F10 opens the menu.
- The Help menu shows the folder of the log in the file manager (Open Log Folder), also with no project open, and tells
  the user when it cannot.
- The window has no full-screen button and no full-screen mode, and the provider pill in the title bar stays clear of
  the window buttons at every window width.
- The welcome screen is shown while no project is open and lists the recent projects as cards; the workspace is not
  built until a project is open.
- Every icon-only button of the main window, the workspace of an open project, and the dialogs has a name, a tooltip,
  and a target of at least 28 by 28 pixels; every field has a name; every menu item has a unique access key; and the
  text of notices, the amber button, and the welcome screen has a contrast of at least 4.5 to 1.

### Test Scenarios

**AppShellSubsystem_ComposeApplication_ChatIsTheChatColumnAndTheTalkKeyTarget**: A composition starts with no
project, and the workspace shows no chat. After a project is created the chat is shown; the talk key of the shell
reaches the chat panel (with no speech model chosen the composer says why nothing started), and is no longer active
after it is released. After the project is closed the chat is not shown. The chat panel is the workspace's chat
content and the shell's push-to-talk target, and the attached dialog service is its inspector launcher. This
scenario is tested by `AppShellSubsystem_ComposeApplication_ChatIsTheChatColumnAndTheTalkKeyTarget`.

**AppShellSubsystem_ComposeApplication_ChatPanelFollowsTheOpenProject**: A composition starts with no project, and its
chat panel cannot be used. After a project is created the panel works with the composition's composer; a message typed
in the composer and sent through the panel's command is the one entry of its transcript. After the project is closed the
transcript is empty. This scenario is tested by `AppShellSubsystem_ComposeApplication_ChatPanelFollowsTheOpenProject`.

**AppShellSubsystem_ComposeApplication_AnnotationLayerIsOnThePictureAndFollowsTheOpenProject**: A composition starts
with no project, and the layer for marks does not allow marks. The layer is the overlay of the preview pane and its tool
bar is in the toolbar slot of the stage. After a project is created marks are allowed; after the project is closed they
are not.
This scenario is tested by `AppShellSubsystem_ComposeApplication_AnnotationLayerIsOnThePictureAndFollowsTheOpenProject`.

**AppShellSubsystem_ComposeApplication_ComposerFollowsTheOpenProject**: A composition starts with no project, and its
composer has none. After a project is created the composer works in the project's folder and accepts typed text; after
the project is closed it has no project, no draft, no marks, and refuses typing. This scenario is tested by
`AppShellSubsystem_ComposeApplication_ComposerFollowsTheOpenProject`.

**AppShellSubsystem_ComposeApplication_LoadsSettingsListsRecentProjectsAndLogs**: A first run creates a project and
stores a model name, then ends. A second composition over the same folders has the stored model name in effect,
lists the project in the recent projects menu with no project open, and the log holds both the start and stop
entries. This scenario is tested by `AppShellSubsystem_ComposeApplication_LoadsSettingsListsRecentProjectsAndLogs`.

**AppShellSubsystem_ProjectLifecycle_NewSaveCloseReopenFromRecent**: The user creates a project through the New
Project dialog, an image is added and the explorer refreshed, the project is saved and closed, and the first
recent project is opened. The title and explorer follow each step and the reopened project has a modified time.
This scenario is tested by `AppShellSubsystem_ProjectLifecycle_NewSaveCloseReopenFromRecent`.

**AppShellSubsystem_ReopenProject_LastShownPicture_IsSelectedAndDrawn**: The composed application creates a project
with two pictures, the second is shown, and the project is closed; a second composition over the same folders opens the
project from the list of recent projects, and the second picture is selected in the explorer and drawn by the preview.
This scenario is tested by `AppShellSubsystem_ReopenProject_LastShownPicture_IsSelectedAndDrawn`.

**AppShellSubsystem_ManageFiles_RenameAndDelete_UpdateFolderAndExplorer**: A project with two images has the first
selected; the user renames it and then deletes the renamed file after confirming. The folder and the list show
each change and no message was shown. This scenario is tested by
`AppShellSubsystem_ManageFiles_RenameAndDelete_UpdateFolderAndExplorer`.

**AppShellSubsystem_Settings_DialogOk_StoresChoicesForNextRun**: The user edits the AI provider page in the
settings dialog opened from the shell and chooses OK; a new composition has the model name in effect. This scenario
is tested by `AppShellSubsystem_Settings_DialogOk_StoresChoicesForNextRun`.

**AppShellSubsystem_Settings_ComposedShell_HostsAiProviderAndSpeechPages**: The Settings command of a composed shell
shows a dialog whose pages are titled AI Provider, Speech, Style Kits, and Appearance, in that order, and the second
page is the Speech page, the third is the Style Kits page, and the fourth is the Appearance page. This scenario is
tested by `AppShellSubsystem_Settings_ComposedShell_HostsAiProviderAndSpeechPages`.

**AppShellSubsystem_About_ComposedShell_ShowsIdentityVersionAndLibraries**: The About command of a composed shell
shows a dialog with the application name, a non-blank version, and six libraries. This scenario is tested by
`AppShellSubsystem_About_ComposedShell_ShowsIdentityVersionAndLibraries`.

**AppShellSubsystem_ComposeApplication_StyleKitsPickerDefaultToolsAndExporterAreWired**: A composition whose user chose
`clean` as the default kit finds the three kits that come with the program, shows no picker with no project, gives a
project created through the shell the kit `clean` as its style (the picker selects it and the title bar shows it),
describes the tools `style_get` and `style_check`, and, when the user exports the picture that is shown, asks which
size to export at. This scenario is tested by
`AppShellSubsystem_ComposeApplication_StyleKitsPickerDefaultToolsAndExporterAreWired`.

**AppShellSubsystem_CheckAgainstStyle_ComposedShell_ShowsNotesInThePreview**: A composed application with a project that
shows a picture of a lime green that the kit Clean does not have: the command is usable; with no style it shows a
message that says so and the notes stay empty; after the kit Clean is chosen it lists a `style-summary` note that says
FAILED and a `style-off-palette` note that names the lime green and opens the list; after another file is drawn the
notes of the style are gone. This scenario is tested by
`AppShellSubsystem_CheckAgainstStyle_ComposedShell_ShowsNotesInThePreview`.

**AppShellSubsystem_PictureMenu_ComposedApplication_RunsTheImageCommandsAndIsOffWhileMarking**: A composed application
with a project that shows a 32 by 16 picture: the preview's copy and export commands are the shell's Copy Image and
Export as PNG commands and both can run; running the copy command through the preview puts the shown picture on the
clipboard of the dialog service; the menu of the picture is on, and with each of the rectangle, ellipse, freehand, and
arrow tools chosen the menu and dragging out are both off; with no tool both are on again. This scenario is tested by
`AppShellSubsystem_PictureMenu_ComposedApplication_RunsTheImageCommandsAndIsOffWhileMarking`.

**MainWindowView_PictureMenu_ShownPicture_RunsTheImageCommandsAndStaysClosedWhileMarking**: In the composed main window
(a headless UI test in `MainWindowViewTests.cs`) over a counting exporter, with a project that shows a picture, a
right-click on the picture opens the menu of the picture and its Copy image item reaches the exporter once; Shift+F10
with the stage focused opens it again and its Export as PNG item reaches the exporter once; with the rectangle tool
chosen a right-click on the picture opens nothing; with the drawing layer focused while the tool is chosen and the tool
then put away, the layer keeps the focus and Shift+F10 opens the menu. This scenario is tested by
`MainWindowView_PictureMenu_ShownPicture_RunsTheImageCommandsAndStaysClosedWhileMarking`.

**AppShellSubsystem_StyleKits_ComposedShell_ShowsTheWindowOnTheCatalogOfTheApplication**: With the kits read, the Style
Kits command of a composed shell is usable, gives the dialog service one window that lists the three kits that come with
the program, and a kit that is made in that window is in the folder of the user of the composition and was offered to
the editor. This scenario is tested by
AppShellSubsystem_StyleKits_ComposedShell_ShowsTheWindowOnTheCatalogOfTheApplication.

**AppShellSubsystem_ComposeApplication_CopilotIsBuiltFromItsFoldersAndFeedsTheSettingsPage**: A composition without the
folder for the local data has no copilot and an AI Provider page without a connection check. A composition with the
folder, over a stand-in Ollama server that has the model, has an `AgentService`, and on its page, after Ollama and the
model are chosen, Check connection finds the provider usable by asking the server once at the address of the page;
no agent was made. This scenario is tested by
`AppShellSubsystem_ComposeApplication_CopilotIsBuiltFromItsFoldersAndFeedsTheSettingsPage`.

**AppShellSubsystem_ComposeApplication_CopilotAsksForSettingsAndIsCheckedAgainWhenTheyChange**: The settings choose
GitHub Copilot with a starter that says that Copilot is not signed in, and the panel shows the sign-in sentence (it
tells the user to run `copilot` and type `/login`); the panel asks for the settings and the settings dialog is opened
once; a change of the recent projects asks nothing of the server; a change to Ollama with a model of the server makes
the panel check again and the banner goes away. This scenario is tested by
`AppShellSubsystem_ComposeApplication_CopilotAsksForSettingsAndIsCheckedAgainWhenTheyChange`.

**AppShellSubsystem_ComposeApplication_CopilotWritesFile_ExplorerSelectsItAndPreviewDrawsIt**: A scripted model says a
word, writes `box.svg` with the project tool, and says that it is drawn. After the message is sent the file has the
drawing, the explorer selects it, the preview shows a picture of 40 by 20, and the transcript holds the message, the
words, the tool row, and the last words. This scenario is tested by
`AppShellSubsystem_ComposeApplication_CopilotWritesFile_ExplorerSelectsItAndPreviewDrawsIt`.

**AppShellSubsystem_ComposeApplication_DisposeStopsTheCopilotAndTheWiring**: After the panel checked the provider the
composition is disposed twice and the AI provider settings are changed; the factory of the agents was disposed once and
the server was not asked again. This scenario is tested by
`AppShellSubsystem_ComposeApplication_DisposeStopsTheCopilotAndTheWiring`.

**AppShellSubsystem_Themes_PaletteThemesStockControlsInBothVariants**: A stock window with a text block is shown in the
dark and in the light variant (a headless UI test in `AppShellThemeTests.cs`); its background is the pane surface of the
variant, the text is the primary text color, the system accent is the brand accent, and the two variants differ. This
scenario is tested by `AppShellSubsystem_Themes_PaletteThemesStockControlsInBothVariants`.

**AppShellSubsystem_Themes_SettingsChoiceChangesTheVariantOfTheOpenWindow**: The application is composed for the running
application and its main window is shown (a headless UI test in `AppShellThemeTests.cs`); the settings are updated to
the dark theme, to the light theme, and to follow the system; after each the window has the variant, and the background
of the window is the pane surface of the variant. This scenario is tested by
`AppShellSubsystem_Themes_SettingsChoiceChangesTheVariantOfTheOpenWindow`.

**AppShellSubsystem_Themes_TabKeyShowsTheFocusRingOnTheFocusedControlOnly**: An icon button, a tool toggle, a pill
button, and a splitter are in a window (a headless UI test in `AppShellThemeTests.cs`); the Tab key is pressed four
times and after each press the ring is in the focus color on the control that has the focus and transparent on the
others. This scenario is tested by `AppShellSubsystem_Themes_TabKeyShowsTheFocusRingOnTheFocusedControlOnly`.

**AppShellSubsystem_Icons_IconInButtonTakesThePrimaryTextColorOfTheVariant**: A stock button holds an icon of class
`icon` in a window in the dark and in the light variant (a headless UI test in `AppShellThemeTests.cs`); the icon is 16
by 16 and its foreground is the primary text color of the variant. This scenario is tested by
`AppShellSubsystem_Icons_IconInButtonTakesThePrimaryTextColorOfTheVariant`.

**ThirdPartyNotices_Published**: The notice of the third-party icons is in the published folder, which the installer
takes whole; it is checked by FileAssert in the build of the installer and is described in the system verification
document. This scenario is tested by `ThirdPartyNotices_Published`, which is run in CI only.

**AppShellSubsystem_Create_NullArguments_Throw**: Composing with a missing logger, settings service, or scheduler
is refused. This scenario is tested by `AppShellSubsystem_Create_NullArguments_Throw`.

**MainWindowView_Show_HasTitleBarWithMenuAndTheDesignSizes**: The composed main window is shown (a headless UI test in
`MainWindowViewTests.cs`); the title bar holds the menu, the window is 1440 by 900 with a minimum of 960 by 600, and
room is kept for the buttons of the system. `MainWindowView_TitleBar_ShowsProjectNameThenApplicationName` shows the
project name in bold with the application name after it, and
`MainWindowView_ProviderPill_InTheTitleBar_OpensTheSettingsOnTheProviderPage` shows that the AI provider pill is in the
title bar and that using it opens the settings on the AI Provider page.
`MainWindowView_ApplyCaptionReserve_ToleratesMissingControls` shows that the reserves are set from the platform and that
a missing control is left alone. The crash while the XAML loads depends on the order of events on a real Win32 window
and cannot be reproduced in a headless test, so no headless test covers it; the headless tests cover only the pure
decision (`CaptionReserve`) and `ApplyCaptionReserve`. The guard for the start while the window loads is the launch
smoke test (`smoke.ps1`, run in CI on Windows), which starts the published program, together with the manual launch
check in `canvas-pilot.md`. The caption buttons, dragging the empty strip, and snap layouts also need a real window and
are checked by hand before a release.

**MainWindowView_StatusBar_AlwaysShownAndReportsThePicture**: The window is shown with no project and with a project
(a headless UI test in `MainWindowViewTests.cs`); the status bar is shown at one height in both states, says that no
project is open and then that no picture is selected, and, once a picture is shown, names its file, size, format, and
render time. This scenario is tested by `MainWindowView_StatusBar_AlwaysShownAndReportsThePicture`.

**WelcomeView_RecentProjects_ListCardsAndOpenAProject**: The welcome screen is shown over recent projects (a headless UI
test in `WelcomeViewTests.cs`); it lists a card for each project, and a card opens its project.
`MainWindowView_Workspace_ChatColumnVisibleOnlyWithProject_ThreeColumns` shows that the workspace and the chat column
are not built before a project is open, and `MainWindowView_RecentProject_Open_ListsFilesAndCloseProjectResetsWindow`
shows that the welcome screen comes back when the project is closed.

**WorkspaceLayout_WindowWidth_NothingIsCroppedAndTheExplorerGivesUpRoomFirst**: The main window is shown at several
widths (a headless UI test in `WorkspaceLayoutViewTests.cs`); the explorer gives up room first, then the chat column,
the stage keeps at least 360 pixels, and nothing is cropped at 960.
`WorkspaceLayout_Splitters_SavedWidthsUsedAndKeyboardChoiceSaved` shows that saved widths are used and that a choice
made with the arrow keys is saved, and `WorkspaceLayout_CloseWindow_SavesTheSizeAndANewWindowOpensWithIt` shows that
closing saves the size and that a new window opens with it.

**Accessibility_Windows_ControlsHaveNamesTooltipsFocusAndSize**: The welcome screen, the workspace of an open project,
About, New Project, Style Kits, and every page of the settings are walked in both theme variants (a
headless UI test in `AccessibilityViewTests.cs`); every button that shows no text has a name and a tooltip, can take the
keyboard focus, and is at least 28 by 28 pixels, and every text field, list, tree, drop-down, and slider has a name.
`Accessibility_MainMenu_EveryEntryHasAUniqueAccessKey` checks the access keys of the menus,
`Accessibility_ButtonThemes_TabKeyShowsTheFocusRingOnTheFocusedButtonOnly` the focus ring of the main, quiet, and card
buttons, and `Accessibility_Colors_NoticesAndWelcomeTextAreReadable` the contrast of the text of notices, the amber
button, and the welcome backdrop.

### Screenshot Generation (Opt-In Tool)

The pictures of the README and the user guide are drawn from the real application by headless UI tests of the `UiTests`
project, so that they cannot drift from what the program shows. `ScreenshotSupport` shows a window at a fixed size and
theme in the headless Avalonia platform with Skia and the embedded Inter font, lets it settle, and saves the drawn frame
as a PNG. The screenshot tests carry the category `Screenshots` and skip themselves unless the environment variable
`CANVASPILOT_SCREENSHOT_DIR` names an output folder, so the normal run of `build.ps1` writes nothing. The pictures are
the main window in a conversation (dark and light), the main window with the picture that the copilot drew in a real
session (a continuous-compliance pipeline overview, kept as the data `ScreenshotData/compliance-pipeline.svg` of the
test assembly, with its tool rows and the cost line of the turn), the welcome screen, and the Style Kits manager; the
card of a project on the welcome screen shows the picture that was changed last, so the demonstration writes the main
picture after the plain ones. The two texts of the status bar that depend on the clock are fixed by the demonstration,
so that `-Check` is repeatable: the modified time of the project is rewritten in the project file (and the project is
opened again), and the render time of the preview pane is set. The script `docs/images/render-screenshots.ps1` sets the
variable and runs only those tests; with `-Check` it compares fresh pictures with the committed ones using a tolerance,
and it is not part of the continuous integration because text hinting is not bit-for-bit the same on every operating
system. The tool is not linked to a requirement; two tests keep it honest in every run:
`ScreenshotSupport_Capture_WritesPngOfRequestedSize` proves that a drawn window is saved as a PNG of exactly the
requested size that is not a single flat color, in both theme variants, and
`ScreenshotSmoke_MainWindow_WritesBothThemes` is the opt-in smoke test of the whole route.

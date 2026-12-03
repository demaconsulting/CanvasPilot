## Avalonia Verification

This document provides the verification evidence for the Avalonia OTS software item. Requirements for this OTS item
are defined in the Avalonia OTS Software Requirements document.

### Required Functionality

Avalonia (the `Avalonia`, `Avalonia.Skia`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`, `Avalonia.Desktop`, and
`Avalonia.Headless.XUnit` packages) shows modal dialogs over a window, shows menu items that follow their commands,
keeps bound controls and view models in step, holds the bytes of a bitmap unchanged, carries a bitmap through the
clipboard, carries a file and a bitmap together in one data transfer item, shows a view model through the data template
that matches it, gives a shown control the resource of the theme variant in effect, and names and numbers the keys and
modifiers that the talk key is made of. The application relies on each of these
behaviors, so each has a requirement and a test.

### Verification Approach

Avalonia has no self-validation mode. It is verified by integration tests in `test/OtsSoftwareTests/AvaloniaTests.cs`
that run the framework's headless platform with the application's own `App` and call the framework with the same kinds
of controls the application uses: windows, a menu item with a command, bound text boxes, a writable bitmap in an image
control, the clipboard of a window, a data transfer item, a content control with a data template, resources for each
theme variant, and the key and modifier enumerations. The tests are the evidence that the framework behaves as the
application relies on, and they are run again before a version upgrade is accepted. The user interface tests of the
application (`test/DemaConsulting.CanvasPilot.UiTests`) repeat part of this evidence through the application's own
views.

The headless platform does not show a real window, does not use the operating system clipboard, cannot show the
file pickers, and cannot complete a drag that leaves the window. How the application looks on a real display, how a
copied picture pastes into another program, how a dragged picture is accepted by other programs, and the
file pickers are checked by hand before a release. These checks are not automated and are not evidence for a
requirement.

### Test Scenarios

#### Avalonia_Window_ShowDialog_CompletesWithCloseResult

**Scenario**: An owner window is shown, a second window is shown modally over it and then closed with a text result.

**Expected**: The dialog is visible while it is open, the pending task completes with the text it was closed with, and
the dialog is not visible afterwards.

**Requirement coverage**: `CanvasPilot-OTS-Avalonia-ShowModalDialogs`.

#### Avalonia_MenuItem_FollowsCommandAndRunsIt

**Scenario**: A window shows a menu whose item is bound to a command that cannot run. The command is then changed so
that it can run, and the item is chosen with the mouse.

**Expected**: The item is disabled while the command cannot run and enabled after it can, it keeps its automation
identifier, and the command runs once when the item is chosen.

**Requirement coverage**: `CanvasPilot-OTS-Avalonia-ShowMenusThatFollowCommands`.

#### Avalonia_DataBinding_FollowsViewModelInBothDirections

**Scenario**: A window title and a text box are bound to the same property of a view model. The property is changed,
then the text box text is edited.

**Expected**: The title and text box show the property, follow its change, and the edit reaches the view model.

**Requirement coverage**: `CanvasPilot-OTS-Avalonia-BindControlsToViewModels`.

#### Avalonia_WriteableBitmap_KeepsWrittenPixelsAndIsShownByImageControl

**Scenario**: A writable bitmap of 2 x 1 pixels in blue, green, red, alpha order with premultiplied alpha receives
two pixels through its framebuffer, is shown by an image control, and is read back.

**Expected**: The pixels read back are the pixels written, the size and pixel format are those requested, and the image
control holds the bitmap.

**Requirement coverage**: `CanvasPilot-OTS-Avalonia-DisplayPixelBuffers`.

#### Avalonia_Clipboard_Bitmap_RoundTrips

**Scenario**: A bitmap of 3 x 2 pixels is put on the clipboard of a window and read back.

**Expected**: A bitmap of the same size is returned.

**Requirement coverage**: `CanvasPilot-OTS-Avalonia-TransferPicturesViaClipboard`.

#### Avalonia_DataTransfer_ItemWithFileAndBitmap_CarriesBothFormats

**Scenario**: A PNG file is written to a temporary path, the window's storage provider gives the storage file for it,
and one data transfer item is given that file and a bitmap of 3 x 2 pixels and is added to a data transfer.

**Expected**: The item and the transfer offer both the file format and the bitmap format, the transfer returns a file
with the file's name, and it returns a bitmap of 3 x 2 pixels.

**Requirement coverage**: `CanvasPilot-OTS-Avalonia-DataTransferFileAndBitmap`.

#### Avalonia_ContentControl_ViewModelContent_IsShownThroughTheMatchingDataTemplate

**Scenario**: A window has a data template that builds a named text block for one view model type; one content control
holds such a view model and another holds plain text.

**Expected**: The first control shows the view that the template built, with the view model as its data context and its
bound text; the second control shows its text but not that view, and the template built one view only.

**Requirement coverage**: `CanvasPilot-OTS-Avalonia-ShowViewThroughDataTemplate`.

#### Avalonia_ThemeDictionaries_ShownControl_FollowsTheVariantOfTheApplication

**Scenario**: A brush is defined black for the dark and white for the light theme variant, a shown border refers to it,
and the theme variant of the application is set to dark and then to light.

**Expected**: The border is black while the application is dark and white once it is light, without being shown again.

**Requirement coverage**: `CanvasPilot-OTS-Avalonia-FollowThemeVariantResources`.

#### Avalonia_Key_NamesAndRuns_ReadBackAndRunWithoutAGap

**Scenario**: The letter keys A to Z, the digit keys D0 to D9, and the function keys F1 to F24 are named by counting
from the first key of each run, every name and the names of a few other keys are read back in lower and in upper case,
and the four modifiers are compared.

**Expected**: Each run has the expected names without a gap, every name reads back to the key it came from, and Ctrl,
Alt, Shift, and the Windows key are four separate flags that combine.

**Requirement coverage**: `CanvasPilot-OTS-Avalonia-NameKeysAndModifiers`.

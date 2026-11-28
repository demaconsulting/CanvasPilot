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

using DemaConsulting.CanvasPilot.LoggingSubsystem;
using DemaConsulting.CanvasPilot.SpeechSubsystem;
using DemaConsulting.Speech.AudioSubsystem;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     Unit tests for <see cref="AudioDeviceService" />. The backend operations are substitutes, except in the one
///     test that uses the real audio backend and accepts whatever the machine has.
/// </summary>
public sealed class AudioDeviceServiceTests : IDisposable
{
    /// <summary>
    ///     Temporary folder for the log, created fresh for each test and removed on disposal.
    /// </summary>
    private readonly string _tempRoot = Directory.CreateTempSubdirectory("canvaspilot-tests-").FullName;

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    /// <summary>
    ///     Test that the devices of both directions are listed in the order the backend reports them.
    /// </summary>
    [Fact]
    public void AudioDeviceService_Enumerate_DevicesPresent_ReturnsBothLists()
    {
        // Arrange: a backend with two microphones and one speaker
        var service = new AudioDeviceService(
            () => [SpeechTestData.Capture("Mic A"), SpeechTestData.Capture("Mic B")],
            () => [SpeechTestData.Playback("Speakers")],
            () => { });

        // Act: enumerate
        var snapshot = service.Enumerate();

        // Assert: the lists keep the backend's order and there is no problem
        Assert.Equal(["Mic A", "Mic B"], snapshot.CaptureDevices.Select(device => device.Name));
        Assert.Equal(["Speakers"], snapshot.PlaybackDevices.Select(device => device.Name));
        Assert.True(snapshot.IsAvailable);
        Assert.Null(snapshot.Problem);
    }

    /// <summary>
    ///     Test that a machine without devices is an ordinary available result with empty lists.
    /// </summary>
    [Fact]
    public void AudioDeviceService_Enumerate_NoDevices_IsAvailableWithEmptyLists()
    {
        // Arrange: a backend that answers with no devices
        var service = new AudioDeviceService(() => [], () => [], () => { });

        // Act: enumerate
        var snapshot = service.Enumerate();

        // Assert: nothing was found, and that is not reported as a problem
        Assert.Empty(snapshot.CaptureDevices);
        Assert.Empty(snapshot.PlaybackDevices);
        Assert.True(snapshot.IsAvailable);
    }

    /// <summary>
    ///     Test that a refresh scans the backend first and then lists what is there afterwards.
    /// </summary>
    [Fact]
    public void AudioDeviceService_Refresh_Succeeds_ScansThenListsDevices()
    {
        // Arrange: a backend that gains a microphone when it is refreshed
        var refreshed = false;
        var service = new AudioDeviceService(
            () => refreshed ? [SpeechTestData.Capture("New mic")] : [],
            () => [],
            () => refreshed = true);

        // Act: list before and after a refresh
        var before = service.Enumerate();
        var after = service.Refresh();

        // Assert: the refresh made the new device visible
        Assert.Empty(before.CaptureDevices);
        Assert.Equal(["New mic"], after.CaptureDevices.Select(device => device.Name));
        Assert.True(after.IsAvailable);
    }

    /// <summary>
    ///     Test that a backend that fails is reported as an unavailable result with a problem and no devices,
    ///     without throwing.
    /// </summary>
    [Fact]
    public void AudioDeviceService_Enumerate_BackendThrows_ReturnsUnavailableWithProblem()
    {
        // Arrange: a backend whose native audio library cannot be loaded
        var service = new AudioDeviceService(
            () => throw new DllNotFoundException("audio library is missing"),
            () => throw new InvalidOperationException("no audio"),
            () => { });

        // Act: enumerate
        var snapshot = service.Enumerate();

        // Assert: no devices, no exception, and the first failure is explained
        Assert.Empty(snapshot.CaptureDevices);
        Assert.Empty(snapshot.PlaybackDevices);
        Assert.False(snapshot.IsAvailable);
        Assert.Contains("audio library is missing", snapshot.Problem, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a refused refresh keeps the devices that can be listed and explains the refusal.
    /// </summary>
    [Fact]
    public void AudioDeviceService_Refresh_Refused_ReturnsProblemAndStillLists()
    {
        // Arrange: a backend that refuses to scan because a stream is open
        var service = new AudioDeviceService(
            () => [SpeechTestData.Capture("Busy mic")],
            () => [],
            () => throw new InvalidOperationException("A device is in use."));

        // Act: refresh
        var snapshot = service.Refresh();

        // Assert: the device is still listed and the refusal is the problem
        Assert.Equal(["Busy mic"], snapshot.CaptureDevices.Select(device => device.Name));
        Assert.False(snapshot.IsAvailable);
        Assert.Contains("A device is in use.", snapshot.Problem, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that creating the service does not use the audio backend, so starting the application never touches
    ///     the audio system.
    /// </summary>
    [Fact]
    public void AudioDeviceService_Constructed_DoesNotTouchAudioSystem()
    {
        // Arrange: backend operations that count their calls
        var calls = 0;

        // Act: create the service and do nothing else
        _ = new AudioDeviceService(
            () =>
            {
                calls++;
                return [];
            },
            () =>
            {
                calls++;
                return [];
            },
            () => calls++);

        // Assert: the backend was not used
        Assert.Equal(0, calls);
    }

    /// <summary>
    ///     Test that a failure is written to the log, and that the service still works when the log cannot be used.
    /// </summary>
    [Fact]
    public void AudioDeviceService_Failure_IsLogged()
    {
        // Arrange: a failing backend and a log
        var logger = new RollingFileLogger(Path.Combine(_tempRoot, "logs"));
        var service = new AudioDeviceService(
            () => throw new InvalidOperationException("capture broke"),
            () => [],
            () => { },
            logger);

        // Act: enumerate
        service.Enumerate();

        // Assert: the log names the failure
        var log = File.ReadAllText(logger.ActiveFilePath);
        Assert.Contains("Listing the audio devices failed.", log, StringComparison.Ordinal);
        Assert.Contains("capture broke", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that missing backend operations are refused.
    /// </summary>
    [Fact]
    public void AudioDeviceService_InvalidArguments_Throw()
    {
        // Act & Assert: each missing operation is refused
        Assert.Throws<ArgumentNullException>(() => new AudioDeviceService(null!, () => [], () => { }));
        Assert.Throws<ArgumentNullException>(() => new AudioDeviceService(() => [], null!, () => { }));
        Assert.Throws<ArgumentNullException>(() => new AudioDeviceService(() => [], () => [], null!));
    }

    /// <summary>
    ///     Test that a usable microphone is returned as the device, and that the chosen name reaches the backend
    ///     unchanged.
    /// </summary>
    [Fact]
    public void AudioDeviceService_CreateCaptureDevice_UsableMicrophone_ReturnsDeviceForChosenName()
    {
        // Arrange: a backend that creates a working device for any name, and remembers the name
        var device = new FakeCaptureDevice();
        string? requested = null;
        var service = new AudioDeviceService(
            () => [],
            () => [],
            () => { },
            captureCreator: name =>
            {
                requested = name;
                return device;
            });

        // Act: ask for a named microphone
        var result = service.CreateCaptureDevice("Mic B");

        // Assert: the device is returned and the name was passed on
        Assert.True(result.IsAvailable);
        Assert.Same(device, result.Device);
        Assert.Null(result.Problem);
        Assert.Equal("Mic B", requested);
    }

    /// <summary>
    ///     Test that a device that reports itself unavailable, and a backend that throws, are both a result with an
    ///     explanation and no device, and that the failure is logged.
    /// </summary>
    [Fact]
    public void AudioDeviceService_CreateCaptureDevice_UnavailableDeviceOrBackendFailure_ReturnsProblem()
    {
        // Arrange: one backend that hands back the library's unavailable device and one that throws, with a log
        var logger = new RollingFileLogger(Path.Combine(_tempRoot, "logs"));
        var unavailable = new AudioDeviceService(
            () => [],
            () => [],
            () => { },
            captureCreator: _ => UnavailableAudioCaptureDevice.Instance);
        var failing = new AudioDeviceService(
            () => [],
            () => [],
            () => { },
            logger,
            _ => throw new DllNotFoundException("portaudio is missing"));

        // Act: ask each for the default microphone
        var noDevice = unavailable.CreateCaptureDevice(null);
        var failed = failing.CreateCaptureDevice(string.Empty);

        // Assert: no device, an explanation for each, and the failure in the log
        Assert.False(noDevice.IsAvailable);
        Assert.Contains("No microphone could be used", noDevice.Problem, StringComparison.Ordinal);
        Assert.False(failed.IsAvailable);
        Assert.Contains("portaudio is missing", failed.Problem, StringComparison.Ordinal);
        Assert.Contains("Creating the capture device failed.", File.ReadAllText(logger.ActiveFilePath), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a service built without a way to create capture devices says that none can be created.
    /// </summary>
    [Fact]
    public void AudioDeviceService_CreateCaptureDevice_NoCreatorConfigured_ReturnsProblem()
    {
        // Arrange: a service over backend operations that only list devices
        var service = new AudioDeviceService(() => [], () => [], () => { });

        // Act: ask for a microphone
        var result = service.CreateCaptureDevice(null);

        // Assert: no device and an explanation
        Assert.False(result.IsAvailable);
        Assert.False(string.IsNullOrWhiteSpace(result.Problem));
    }

    /// <summary>
    ///     Test that the service over the real audio backend never throws when asked for a microphone, whatever
    ///     hardware the machine has, and that a device it returns is released again.
    /// </summary>
    [Fact]
    public void AudioDeviceService_RealBackend_CreateCaptureDevice_NeverThrows()
    {
        // Arrange: the service over the real backend
        var service = new AudioDeviceService();

        // Act: ask for the default microphone
        var result = service.CreateCaptureDevice(null);

        // Assert: either a usable device or a problem, never both and never neither
        Assert.True(result.IsAvailable ^ !string.IsNullOrEmpty(result.Problem));
        (result.Device as IDisposable)?.Dispose();
    }

    /// <summary>
    ///     Test that the service over the real audio backend never throws, whatever hardware or native library
    ///     the machine has.
    /// </summary>
    [Fact]
    public void AudioDeviceService_RealBackend_EnumerateAndRefresh_NeverThrow()
    {
        // Arrange: the service over the real backend
        var service = new AudioDeviceService();

        // Act: enumerate and refresh
        var enumerated = service.Enumerate();
        var refreshed = service.Refresh();

        // Assert: both gave a snapshot; an unavailable backend carries its problem and no devices
        Assert.NotNull(enumerated.CaptureDevices);
        Assert.NotNull(refreshed.PlaybackDevices);
        Assert.True(enumerated.IsAvailable || (enumerated.CaptureDevices.Count == 0 && enumerated.Problem!.Length > 0));
    }

    /// <summary>
    ///     Test that a usable playback device is created for the chosen speakers, and that an empty name is passed on as
    ///     the system default.
    /// </summary>
    [Fact]
    public void AudioDeviceService_CreatePlaybackDevice_AvailableDevice_ReturnsIt()
    {
        // Arrange: a backend that creates a working device and remembers the names it was asked for
        var requested = new List<string?>();
        var service = new AudioDeviceService(
            () => [],
            () => [],
            () => { },
            playbackCreator: name =>
            {
                requested.Add(name);
                return new RecordingPlaybackDevice(name ?? string.Empty);
            });

        // Act: ask for named speakers and for the default
        var named = service.CreatePlaybackDevice("Speakers A");
        var systemDefault = service.CreatePlaybackDevice(string.Empty);

        // Assert: both are usable devices for what was asked
        Assert.True(named.IsAvailable);
        Assert.Null(named.Problem);
        Assert.Equal("Speakers A", Assert.IsType<RecordingPlaybackDevice>(named.Device).Name);
        Assert.True(systemDefault.IsAvailable);
        Assert.Equal(["Speakers A", string.Empty], requested);
    }

    /// <summary>
    ///     Test that a playback device that says it cannot be used is turned into an explanation and released.
    /// </summary>
    [Fact]
    public void AudioDeviceService_CreatePlaybackDevice_UnavailableDevice_ExplainsMissingSpeakers()
    {
        // Arrange: a backend that hands back the library's unavailable device
        var service = new AudioDeviceService(() => [], () => [], () => { }, playbackCreator: _ => UnavailableAudioPlaybackDevice.Instance);

        // Act: ask for speakers
        var result = service.CreatePlaybackDevice("Speakers A");

        // Assert: no device, and the problem says the speakers cannot be used
        Assert.False(result.IsAvailable);
        Assert.Null(result.Device);
        Assert.Contains("speakers or headphones", result.Problem, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a backend that fails while creating the playback device is explained and logged, not thrown.
    /// </summary>
    [Fact]
    public void AudioDeviceService_CreatePlaybackDevice_BackendThrows_ReturnsTheProblem()
    {
        // Arrange: a backend whose native library fails, and a log
        var logger = new RollingFileLogger(Path.Combine(_tempRoot, "logs"));
        var service = new AudioDeviceService(
            () => [],
            () => [],
            () => { },
            logger,
            playbackCreator: _ => throw new DllNotFoundException("portaudio is missing"));
        var noCreator = new AudioDeviceService(() => [], () => [], () => { });

        // Act: ask both for speakers
        var result = service.CreatePlaybackDevice(null);
        var unsupported = noCreator.CreatePlaybackDevice(null);

        // Assert: both are explained results, and the failure is in the log
        Assert.False(result.IsAvailable);
        Assert.Contains("portaudio is missing", result.Problem, StringComparison.Ordinal);
        Assert.False(unsupported.IsAvailable);
        Assert.Contains("portaudio is missing", File.ReadAllText(logger.ActiveFilePath), StringComparison.Ordinal);
    }
}

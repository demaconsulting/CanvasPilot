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

using Microsoft.Extensions.Logging;

namespace OtsSoftwareTests;

/// <summary>
///     Self-validation tests for the Microsoft.Extensions.Logging off-the-shelf software item (the
///     Microsoft.Extensions.Logging.Abstractions package): the logger interface through which the Copilot runtime writes
///     its log to a logger of the application. They use a logger of their own and no Copilot CLI.
/// </summary>
public class ExtensionsLoggingTests
{
    /// <summary>
    ///     Test that an entry written through the logging extension methods reaches the Log method of a logger that the
    ///     application implements with its level, its event id, its exception, and a formatter that gives the message with
    ///     its values in place.
    /// </summary>
    [Fact]
    public void ExtensionsLogging_LoggerExtensions_EntryReachesTheApplicationLogger()
    {
        // Arrange: a logger of the application that records what it gets, and an exception
        var logger = new RecordingLogger(_ => true);
        var failure = new InvalidOperationException("boom");

        // Act: write an error with values and a debug line, as a library does
        logger.LogError(new EventId(7, "Start"), failure, "Runtime {Name} failed after {Count} tries", "copilot", 3);
        logger.LogDebug("Detail {Value}", 1);

        // Assert: both entries arrived with their level, event id, exception, and formatted message
        Assert.Equal(2, logger.Entries.Count);
        var error = logger.Entries[0];
        Assert.Equal(LogLevel.Error, error.Level);
        Assert.Equal(7, error.EventId.Id);
        Assert.Same(failure, error.Exception);
        Assert.Equal("Runtime copilot failed after 3 tries", error.Message);
        Assert.Equal(LogLevel.Debug, logger.Entries[1].Level);
        Assert.Equal("Detail 1", logger.Entries[1].Message);
    }

    /// <summary>
    ///     Test that an entry written through a precompiled log message asks the logger whether its level is enabled and
    ///     reaches the logger only when it is.
    /// </summary>
    [Fact]
    public void ExtensionsLogging_LoggerMessage_LevelNotEnabled_DoesNotReachTheLogger()
    {
        // Arrange: a logger that enables warnings and above, and two precompiled messages
        var logger = new RecordingLogger(level => level >= LogLevel.Warning);
        var information = LoggerMessage.Define<string>(LogLevel.Information, new EventId(1), "Started {Name}");
        var warning = LoggerMessage.Define<string>(LogLevel.Warning, new EventId(2), "Slow {Name}");

        // Act: write one of each
        information(logger, "runtime", null);
        warning(logger, "runtime", null);

        // Assert: only the enabled level reached the logger
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("Slow runtime", entry.Message);
    }

    /// <summary>
    ///     One entry that the <see cref="RecordingLogger" /> received.
    /// </summary>
    /// <param name="Level">The level.</param>
    /// <param name="EventId">The event id.</param>
    /// <param name="Exception">The exception, or <see langword="null" />.</param>
    /// <param name="Message">The message that the formatter gave.</param>
    private sealed record Entry(LogLevel Level, EventId EventId, Exception? Exception, string Message);

    /// <summary>
    ///     A logger that the application implements, which records the entries of the levels that it enables.
    /// </summary>
    /// <param name="enabled">Tells whether a level is enabled.</param>
    private sealed class RecordingLogger(Func<LogLevel, bool> enabled) : ILogger
    {
        /// <summary>
        ///     Gets the entries that were received, in order.
        /// </summary>
        public List<Entry> Entries { get; } = [];

        /// <inheritdoc />
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        /// <inheritdoc />
        public bool IsEnabled(LogLevel logLevel)
        {
            return enabled(logLevel);
        }

        /// <inheritdoc />
        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add(new Entry(logLevel, eventId, exception, formatter(state, exception)));
        }
    }
}

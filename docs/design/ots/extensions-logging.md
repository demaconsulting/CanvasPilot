## Microsoft.Extensions.Logging

This document describes the integration and usage design for the `Microsoft.Extensions.Logging` OTS software item: the
`Microsoft.Extensions.Logging.Abstractions` package, which holds the logger interface of the
`Microsoft.Extensions.Logging` namespace.

### Purpose

Microsoft.Extensions.Logging defines the logger interface (`ILogger`) through which .NET libraries write their log.
The Copilot runtime of AgentKit and the Copilot SDK write their log through a logger of this interface that the
application gives them, so that what the runtime reports reaches the log of the application. It is a third-party
library from an unrelated program, and it was not chosen by the application: it is the interface that the AI libraries
take a logger with.

### Features Used

- `ILogger`, which the adapter of the AgentService (`RuntimeLogAdapter`) implements: `Log` with the level, the event id,
  the state, the exception, and the formatter of an entry; `IsEnabled`; and `BeginScope`.
- The logging extension methods (`LogError`, `LogDebug`, and the like) and the precompiled log messages
  (`LoggerMessage`) through which a library writes an entry, and which ask `IsEnabled` before a precompiled entry is
  written.
- The `ILogger` type of the logger property of the request of the agent factory (`AgentCreationRequest.CopilotLogger`)
  and of the request of the starter (`CopilotStartRequest.Logger`), through which the logger reaches the options of the
  runtime.

### Integration Pattern

The package is a transitive reference of the application library through the AI libraries, and it is published beside
the application (`Microsoft.Extensions.Logging.Abstractions.dll`); the implementation package
`Microsoft.Extensions.Logging` is not in the application. The AgentService makes the adapter over the rolling file log
of the application, the AgentProviderFactory passes it on in the request of the starter, and the CopilotRuntimeStarter
puts it on the options of the runtime. The adapter records the level, the category, the event id, and the type of the
exception of an entry and never its message, its state, or its scope. The OTS tests in
`test/OtsSoftwareTests/ExtensionsLoggingTests.cs` write entries through the extension methods and through precompiled
messages to a logger of their own, and check what reaches it. A library upgrade re-runs them before it is accepted.

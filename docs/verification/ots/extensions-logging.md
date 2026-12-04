## Microsoft.Extensions.Logging Verification

This document provides the verification evidence for the Microsoft.Extensions.Logging OTS software item. Requirements
for this OTS item are defined in the Microsoft.Extensions.Logging OTS Software Requirements document.

### Required Functionality

Microsoft.Extensions.Logging (the `Microsoft.Extensions.Logging.Abstractions` package) brings an entry that a library
writes through its logging extension methods to the Log method of a logger that the application implements, with the
level, the event id, the exception, and the formatted message, and writes an entry through a precompiled log message
only when the logger enables its level. The logger that the application gives the Copilot runtime relies on these
behaviors, so they have a requirement and tests.

### Verification Approach

The library has no self-validation mode. It is verified by tests in `test/OtsSoftwareTests/ExtensionsLoggingTests.cs`
that write entries the way a library does, through the extension methods and through precompiled log messages, to a
logger of their own that records what it gets. No Copilot CLI is started. The tests are run again before a version
upgrade is accepted.

### Test Scenarios

#### ExtensionsLogging_LoggerExtensions_EntryReachesTheApplicationLogger

**Scenario**: An error with an event id, an exception, and two values, and a debug line with one value, are written
through the extension methods to a logger that enables every level.

**Expected**: The logger got both entries in order, with their levels, the event id and the exception of the error, and
the messages with the values in place.

**Requirement coverage**: `CanvasPilot-OTS-ExtensionsLogging-DeliverEntriesToApplicationLogger`.

#### ExtensionsLogging_LoggerMessage_LevelNotEnabled_DoesNotReachTheLogger

**Scenario**: An information message and a warning message, defined as precompiled log messages, are written to a
logger that enables warnings and above.

**Expected**: Only the warning reached the logger, with its formatted message.

**Requirement coverage**: `CanvasPilot-OTS-ExtensionsLogging-DeliverEntriesToApplicationLogger`.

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

namespace DemaConsulting.CanvasPilot.AgentSubsystem;

/// <summary>
///     What the tools of the copilot are built for: the open project. A tool pack that needs more than the folder of the
///     project (the project tools, for example, need a picture renderer) gets it from the code
///     that supplies the pack and not from this record, so the record stays small.
/// </summary>
/// <param name="ProjectFolder">
///     The full path of the folder of the open project, which is the working directory of the copilot and the only
///     place its tools may read or write.
/// </param>
/// <param name="ProjectFile">
///     The full path of the project file, which tells where the data of the session is kept (the chat history and the
///     documents that were read), or <see langword="null" /> when it is not known.
/// </param>
/// <param name="ReadAnywhere">
///     Whether the user allows the copilot to read files anywhere on the computer; writing stays inside the project.
/// </param>
/// <param name="PathRules">
///     The folders outside the project that the user also allows, each for reading or for reading and writing; may be
///     <see langword="null" />.
/// </param>
/// <param name="AlwaysDenyNames">
///     The names, separated by commas, that are refused in every folder; may be <see langword="null" />.
/// </param>
public sealed record AgentToolContext(
    string ProjectFolder,
    string? ProjectFile = null,
    bool ReadAnywhere = false,
    IReadOnlyList<SettingsSubsystem.PathAccessRule>? PathRules = null,
    string? AlwaysDenyNames = null);

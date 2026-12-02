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

using CommunityToolkit.Mvvm.ComponentModel;

namespace DemaConsulting.CanvasPilot.SettingsSubsystem;

/// <summary>
///     One folder rule on the AI Provider page, which the user can edit before saving.
/// </summary>
public sealed partial class PathRuleItem : ObservableObject
{
    /// <summary>
    ///     Whether writing is allowed as well as reading.
    /// </summary>
    [ObservableProperty]
    private bool _canWrite;

    /// <summary>
    ///     The names, separated by commas, that are refused in the folder.
    /// </summary>
    [ObservableProperty]
    private string _denyNames;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PathRuleItem" /> class.
    /// </summary>
    /// <param name="folder">The full path of the folder.</param>
    /// <param name="canWrite">Whether writing is allowed as well as reading.</param>
    /// <param name="denyNames">The names, separated by commas, that are refused in the folder.</param>
    public PathRuleItem(string folder, bool canWrite, string denyNames)
    {
        Folder = folder;
        _canWrite = canWrite;
        _denyNames = denyNames;
    }

    /// <summary>
    ///     Gets the full path of the folder.
    /// </summary>
    public string Folder { get; }
}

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


using Xunit;

namespace DemaConsulting.CanvasPilot.TestSupport;

/// <summary>
///     The collection of the test classes that touch state the whole test process shares: the console, the current
///     directory, environment variables, or paths relative to the current directory.
/// </summary>
/// <remarks>
///     Such tests race each other, and any other test that reads the same state, when they run in parallel, so the
///     classes in this collection run one at a time and never beside another test. The source file is compiled into
///     each test project, so the collection is declared once for all of them.
/// </remarks>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ProcessStateCollection
{
    /// <summary>
    ///     The name of the collection, for the <see cref="CollectionAttribute" /> of each class in it.
    /// </summary>
    public const string Name = "Process state";

    /// <summary>
    ///     Prevents instances: the class only carries the definition of the collection.
    /// </summary>
    private ProcessStateCollection()
    {
    }
}

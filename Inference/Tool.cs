
//    P.O.L.D.I. 2 - Private Offline Local Digital Intelligence Two
//    Copyright (C) 2026  Marcel Timm, RhinoDevel
//
//    This program is free software: you can redistribute it and/or modify
//    it under the terms of the GNU General Public License as published by
//    the Free Software Foundation, either version 3 of the License, or
//    (at your option) any later version.
//
//    This program is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//    GNU General Public License for more details.
//
//    You should have received a copy of the GNU General Public License
//    along with this program.  If not, see <https://www.gnu.org/licenses/>.

// Marcel Timm, RhinoDevel, 2026dec22

using System;
using System.Threading;
using System.Threading.Tasks;

namespace PoldiTwo.Inference;

internal class Tool
{
    internal string Name { get; set; } = string.Empty;
    internal string Description { get; set; } = string.Empty;

    /// <remarks>
    /// Is a JSON string.
    /// </remarks>
    internal string Parameters { get; set; } = string.Empty;

    /// <remarks>
    /// Returns result, retrieves tool call function arguments.
    /// </remarks>
    internal required Func<string, CancellationToken, Task<string>>
        GetResultAsync { get; set; }
}
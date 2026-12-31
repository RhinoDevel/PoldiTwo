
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

namespace PoldiTwo.Inference.Api;

internal class Response
{
    /// <remarks>
    /// If set to true, ignore all other fields/members and handle context
    /// "overflow".
    /// </remarks>
    internal bool CtxFullFailure { get; set; }

    internal string AssistantMsg { get; set; } = string.Empty;
    internal int TotalTokenCount { get; set; }

    /// <remarks>
    /// Will be set to 0 for non-reasoning inference OR, if the inference server
    /// does not return the reasoning token count at all.
    /// </remarks>
    internal int LastReasoningTokenCount { get; set; }
}
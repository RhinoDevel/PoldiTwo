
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

// Marcel Timm, RhinoDevel, 2026dec29

using System.Collections.Generic;

namespace PoldiTwo.Chat
{
    internal class Msg
    {
        internal MsgType Type { get; set; } = MsgType.System; // Wrong..

        /// <remarks>
        /// May be null, if <see cref="Type"/> is
        /// <see cref="MsgType.Assistant"/> and it is a tool call assistant msg.
        /// </remarks>
        internal string? Content { get; set; } = null;

        /// <remarks>
        /// Must be set to null, if <see cref="Type"/> is not
        /// <see cref="MsgType.Tool"/>.
        /// </remarks>
        internal string? ToolCallId { get; set; } = null;

        /// <remarks>
        /// Must be set to null, if <see cref="Type"/> is not
        /// <see cref="MsgType.Assistant"/>.
        /// </remarks>
        internal List<ToolCall>? ToolCalls { get; set; } = null;
    }
}

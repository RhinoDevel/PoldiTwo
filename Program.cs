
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

// Marcel Timm, RhinoDevel, 2026dec17

using System;
using System.Text;
using System.Threading.Tasks;
namespace PoldiTwo;

internal static class Program
{
    internal static void ConsoleWrite(
        string text, ConsoleColor foregroundColor, ConsoleColor backgroundColor)
    {
        var fg = Console.ForegroundColor;
        var bg = Console.BackgroundColor;

        Console.ForegroundColor = foregroundColor;
        Console.BackgroundColor = backgroundColor;
        Console.Write(text);
        Console.ForegroundColor = fg;
        Console.BackgroundColor = bg;
    }

    internal static void ConsoleWriteLine(
        string text, ConsoleColor foregroundColor, ConsoleColor backgroundColor)
    {
        ConsoleWrite(text, foregroundColor, backgroundColor);
        Console.WriteLine();
    }

    internal static async Task<int> Main()
    {
        int totalTokenCount = 0;

        Chat.Singleton.ReInit(
            new Chat.Params
            {
                Type = Chat.ApiType.OpenAiCompletions,
                ApiParams = new Chat.Api.Params
                {
                    CutOffMarker = C.D<string>("global:toolCutOffMarker"),
                    MaxToolResultLen = C.D<int>("global:maxToolResultLen"),
                    Model = C.D<string>("openai:model"),
                    ApiKeyCredential = C.D<string>("openai:apiKeyCredential"),
                    Url = C.D<string>("openai:url"),
                    OnCompletionUpdate = (text) => Console.Write(text)
                }
            });

        Console.OutputEncoding = Encoding.UTF8;

        while(true) // Conversation loop.
        {
            string? userPrompt;
            Chat.Api.Response? response;

            ConsoleWriteLine(
                $"[USER] (token count: {totalTokenCount})",
                ConsoleColor.White,
                ConsoleColor.Green);
            userPrompt = Console.ReadLine();

            if(userPrompt is null)
            {
                return 0;
            }
            if(userPrompt.Trim().Length == 0)
            {
                continue;
            }

            ConsoleWriteLine(
                "[ASSISTANT]", ConsoleColor.White, ConsoleColor.Blue);

            response = await Chat.Singleton.SendAsync(userPrompt);
            if(response is null)
            {
                Log.Line("Error: Failed to get response! Exiting..");
                return -1;
            }
            totalTokenCount = response.TotalTokenCount;

            Console.WriteLine();
        }
    }
}

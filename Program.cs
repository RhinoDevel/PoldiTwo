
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
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
namespace PoldiTwo;

internal static class Program
{
    private static CancellationTokenSource? _cts = null;

    private static void ConsoleWrite(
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

    private static void ConsoleWriteLine(
        string text, ConsoleColor foregroundColor, ConsoleColor backgroundColor)
    {
        ConsoleWrite(text, foregroundColor, backgroundColor);
        Console.WriteLine();
    }

    private static void OnCancelKeyPress(
        object? sender, ConsoleCancelEventArgs args)
    {
        var cts = _cts; // May runs in another thread, so doing this (atomic).

        args.Cancel = true; // Always prevents killing the process.

        if(cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        catch(ObjectDisposedException)
        {
            // The request has just finished.
        }
    }

    internal static async Task<int> Main()
    {
        int totalTokenCount = 0;
        int lastReasoningTokenCount = 0;
        List<Inference.Msg> msgs = new();

        Inference.Singleton.ReInit(
            new Inference.Params
            {
                Type = Inference.ApiType.OpenAiCompletions,
                ApiParams = new Inference.Api.Params
                {
                    CutOffMarker = C.D<string>("global:toolCutOffMarker"),
                    MaxToolResultLen = C.D<int>("global:maxToolResultLen"),
                    Model = C.D<string>("openai:model"),
                    ApiKeyCredential = C.D<string>("openai:apiKeyCredential"),
                    Url = C.D<string>("openai:url"),
                    OnCompletionUpdate = text => Console.Write(text)
                }
            });

        Console.OutputEncoding = Encoding.UTF8;

        Console.CancelKeyPress += OnCancelKeyPress;

        while(true) // Conversation loop.
        {
            string? userPrompt;
            Inference.Api.Response? response;

            ConsoleWriteLine(
                $"[USER] (last reasoning tokens: {lastReasoningTokenCount}, non-reasoning total tokens: {totalTokenCount - lastReasoningTokenCount})",
                ConsoleColor.White,
                ConsoleColor.Green);
            userPrompt = Console.ReadLine();

            if(string.IsNullOrWhiteSpace(userPrompt))
            {
                continue;
            }
            userPrompt = userPrompt.Trim();
            if(userPrompt == "@exit") // Hard-coded
            {
                return 0;
            }

            msgs.Add(
                new Inference.Msg
                {
                    Type = Inference.MsgType.User,
                    Content = userPrompt,
                    ToolCallId = null,
                    ToolCalls = null
                });

            ConsoleWriteLine(
                "[ASSISTANT]", ConsoleColor.White, ConsoleColor.Blue);

            _cts = new CancellationTokenSource();
            try
            {
                response = await Inference.Singleton.SendAsync(
                    msgs, _cts.Token);
            }
            catch(OperationCanceledException)
            {
                ConsoleWriteLine(
                    "USER CANCELED", ConsoleColor.White, ConsoleColor.Red);
                msgs.RemoveAt(msgs.Count - 1); // The unanswered user message.
                continue;
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
            }

            if(response is null)
            {
                Log.Line("Error: Failed to get response! Exiting..");
                return -1;
            }
            totalTokenCount = response.TotalTokenCount;
            lastReasoningTokenCount = response.LastReasoningTokenCount;

            Console.WriteLine();
        }
    }
}

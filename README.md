# P.O.L.D.I 2
**P**rivate **O**ffline **L**ocal **D**igital **I**ntelligence **Two**

## About
This is the follow-up to [Poldi](https://github.com/RhinoDevel/poldi).

Instead of using [llama.cpp](https://github.com/ggml-org/llama.cpp) via
[mt_llm](https://github.com/RhinoDevel/mt_llm) Poldi 2 will communicate with the
LLM via [openai-dotnet](https://github.com/openai/openai-dotnet).

The LLM inference can (and should!) still happen locally, Poldi 2 is only using
OpenAI's API to be able to access any kind of inference server supporting that
API.

In addition to that, Poldi 2 will support **tool calling**.

At the moment, Poldi 2 is meant to be used with
[Qwen4-35B-A3B](https://huggingface.co/Qwen/Qwen4-35B-A3B), e.g. with the
inference engine [Basalt](https://github.com/jesdga95/basalt).

For development, a single Nvidia 5060 Ti with 16GB of VRAM is used.

_It is work-in-progress._

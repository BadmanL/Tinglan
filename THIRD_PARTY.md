# Third-party notices

Tinglan application code is licensed under MIT. This license does not replace the licenses of external libraries, services or models. The Windows package includes license texts in `音源引擎/licenses`.

- [Qwen3 0.6B](https://huggingface.co/Qwen/Qwen3-0.6B) from the Qwen team is licensed under Apache 2.0. **Modified in Tinglan 1.3**. The lightweight `qwen.gguf` is derived from [Unsloth Q3_K_S](https://huggingface.co/unsloth/Qwen3-0.6B-GGUF) with token embeddings requantized to Q4_K using llama.cpp b13350. The optional classic build uses Q6_K. The optional [Qwen3 4B](https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF) downloads separately.
- [OpenAI Whisper](https://github.com/openai/whisper), [whisper.cpp](https://github.com/ggml-org/whisper.cpp), [Whisper.net](https://github.com/sandrohanea/whisper.net) and [NAudio](https://github.com/naudio/NAudio) are under MIT. The file named `small.bin` for compatibility contains [multilingual Whisper Tiny Q5_1](https://huggingface.co/ggerganov/whisper.cpp) in the lightweight build, or Small Q5_1 in the classic build.
- [llama.cpp b13350](https://github.com/ggml-org/llama.cpp/releases/tag/b13350) is under MIT. LLVM OpenMP has its own included notice.
- [.NET](https://github.com/dotnet/runtime), Windows Desktop Runtime and [Microsoft WebView2 SDK](https://www.nuget.org/packages/Microsoft.Web.WebView2/) are covered by the license and notice files shipped with their packages.

YouTube Music, YouTube Music Desktop, NetEase Cloud Music, QQ Music and LRCLIB are independent of this project. Songs, artwork and lyrics are not included. They remain the property of their respective rights holders.

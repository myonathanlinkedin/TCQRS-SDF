<div align="center">
  
# 🌀 T-CQRS & SDF
**Causal State Reconstruction and State-Determination-Aware Retrieval for Distributed RAG in .NET 11**

[![License](https://img.shields.io/badge/License-Apache_2.0-blue.svg)](https://opensource.org/licenses/Apache-2.0)
[![.NET](https://img.shields.io/badge/.NET-11.0_Preview-purple.svg)](https://dotnet.microsoft.com/)
[![C#](https://img.shields.io/badge/C%23-13.0-blue.svg)](#)
[![Qdrant](https://img.shields.io/badge/Vector_DB-Qdrant-fd5252.svg)](https://qdrant.tech/)
[![LM Studio](https://img.shields.io/badge/LLM_Host-LM_Studio-3b3b3b.svg)](https://lmstudio.ai/)
[![Tests](https://img.shields.io/badge/Tests-62%2F62_Passed-success.svg)](#)
[![Architecture](https://img.shields.io/badge/Pattern-CQRS_%7C_DAG-orange.svg)](#)
[![Paper](https://img.shields.io/badge/Status-Research_Paper-success.svg)](#)

</div>

Welcome to the official repository for **Topological-CQRS (T-CQRS)** and **State Determination Frontier (SDF)**. This project contains the reference implementation and experimental benchmark suite for evaluating Retrieval-Augmented Generation (RAG) performance under distributed causal faults, out-of-order event delivery, and state contradictions.

---

## 📖 About The Research

Distributed systems often rely on message logs to keep data consistent. But networks drop, delay, and reorder messages in real-world conditions. When out-of-order events arrive, sorting them on the .NET managed heap triggers repeated garbage collection cycles, severely impacting tail latency. 

Querying these event streams with standard RAG brings a separate challenge: **State Blindness**. Embedding search matches text by similarity alone. It cannot tell whether an event is active or has been superseded, causing outdated facts to frequently poison the model's prompt.

### ✨ The Solution
1. **T-CQRS**: Re-sequences out-of-order events directly in memory using value structs and pooled buffers in .NET 11 Preview. **Result:** Zero Gen-0 garbage collections observed across 10,000 disordered ingested events.
2. **SDF (State Determination Frontier)**: An advanced retrieval paradigm that isolates the *active state transition* ($F_q$) and reconstructs its causal ancestor closure ($C_q$). **Result:** Achieved absolute temporal-causal consistency (SDR=1.000) while removing all stale evidence and reducing prompt tokens by 30%.

---

## 🚀 Key Features

- **Zero-Allocation Graph Resolution**: Built leveraging `System.Buffers.ArrayPool<CausalNode>` and advanced `ref struct` semantics.
- **Topological Sorting**: Safely and efficiently resolves causal branching and late-arriving events in memory.
- **SDF RAG Integration**: Plugs directly into LLM pipelines to eliminate hallucination caused by stale facts, executing in-memory lookups in just ~18.02 µs.

---

## 🛠️ Prerequisites

Before you can run the benchmarks or pipeline, you must have the following installed:

1. **[.NET 11.0 Preview](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)** (or newer)
2. **[LM Studio](https://lmstudio.ai/)** (Local LLM hosting)
   - *Target Model:* Any compatible model (e.g., Qwen 3.5, Llama 3)
   - *Port:* Default local HTTP server on port `1234`
3. **[Qdrant Vector Database](https://qdrant.tech/)** 
   - *Port:* Default gRPC/REST ports (`6333`/`6334`)

---

## 🏗️ Getting Started

### 1. Build the Solution
Open a terminal in the root directory and run:
```bash
dotnet build EGPO.slnx
```

### 2. Configure `appsettings.json`
Before running the pipelines, ensure `src/EGPO.Pipeline/appsettings.json` is correctly configured:

```json
{
  "LlmSettings": {
    "BaseUrl": "http://127.0.0.1:1234/v1",
    "ModelName": "qwen3.5-9b-omnicoder-claude-polaris",
    "Temperature": 0.3
  },
  "QdrantSettings": {
    "Host": "localhost",
    "Port": 6334,
    "CollectionName": "fever_collection"
  },
  "EgpoSettings": {
    "DefaultTemperature": 0.5,
    "DiversityWeight": 1.0,
    "Alpha": 0.001,
    "TokenBudget": 2048
  }
}
```

*Note: The pipeline will automatically create the `fever_collection` in Qdrant if it does not exist.*

### 3. Run the Experiments
We have provided a PowerShell script to automatically execute the core experimental pipelines (Baseline, Information Gain, and Information Gain + Provenance).

```powershell
.\run_experiments.ps1
```

**Execution Flow:**
1. Evaluates the `Baseline` retrieval mode.
2. Evaluates the `IG` (Information Gain) retrieval mode.
3. Evaluates the `IG+Prov` (Information Gain + Provenance) retrieval mode.
4. Generates JSON metric reports inside the `experiments/results/` folder.

*(To run specific benchmarks manually, navigate to `src/EGPO.Pipeline` or `src/TCQRS.Benchmarks` and use standard `dotnet run` commands).*

---

## 📂 Project Structure

- `src/TCQRS.Core/` — Core architectural data structures (Causal nodes, State vectors).
- `src/TCQRS.Evaluator/` — The Topological Resolver and GC-free buffer pool implementation.
- `src/EGPO.Pipeline/` — Main pipeline orchestrator for testing retrieval strategies.
- `src/EGPO.Retriever/` — Qdrant integration and Schema builders.
- `src/TCQRS.Benchmarks/` — Synthetic chaotic e-commerce event generators and performance profiling.
- `experiments/` — Output directory for LLM trace logs and JSON result metrics.

---

## 📜 License & Citation

This project is licensed under the **Apache License 2.0**. 

If you use this codebase, reproduce our benchmarks, or adapt the T-CQRS/SDF architecture for your own research or commercial projects, please ensure proper attribution by citing the repository and linking back to the original authors.

**Authors:**
- **[Mateus Yonathan](https://www.linkedin.com/in/siyoyo/)** — Full Stack Engineer & Independent Researcher
- **[Gheorghe Chesler](https://huggingface.co/nightmedia/)** — Software Architect

```text
Copyright 2026 Mateus Yonathan & Gheorghe Chesler

Licensed under the Apache License, Version 2.0 (the "License");
you may not use this file except in compliance with the License.
You may obtain a copy of the License at

    http://www.apache.org/licenses/LICENSE-2.0

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
See the License for the specific language governing permissions and
limitations under the License.
```

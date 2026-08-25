# T-CQRS: Topological Command Query Responsibility Segregation & State Determination Frontier (SDF)

Welcome to the official repository for **T-CQRS** (Topological CQRS) and **SDF** (State Determination Frontier) retrieval architectures. 

This repository contains the reference implementation and experimental benchmark suite for evaluating Retrieval-Augmented Generation (RAG) performance under distributed causal faults, out-of-order event delivery, and state contradictions in .NET.

## 🌟 Overview

Traditional Event Sourcing and CQRS architectures struggle with out-of-order events, often leading to Gen-0 GC pressure and state blindness during temporal rollbacks. 

**T-CQRS** solves this by leveraging topological graph resolution directly in memory.
**SDF** (State Determination Frontier) is an advanced retrieval paradigm that isolates the *active state transition* ($F_q$) and reconstructs its causal ancestor closure ($C_q$), ensuring absolute temporal-causal consistency (SDR=1.000) for RAG applications.

## 🚀 Key Features

- **Zero Gen-0 Allocation Resolution**: Built on `.NET 11` using `System.Buffers.ArrayPool<CausalNode>` and advanced `ref struct` semantics.
- **Topological Graph Sorting**: Safely resolves causal branching and late-arriving events in distributed systems.
- **SDF RAG Integration**: Integrates directly with LLM pipelines to eliminate stale-fact hallucination and prompt redundancy.

---

## 🛠️ Prerequisites

Before you can run the benchmarks or pipeline, you must have the following installed:

1. **[.NET 11.0 Preview](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)** (or newer)
2. **[LM Studio](https://lmstudio.ai/)** (Local LLM hosting)
   - *Target Model:* Any compatible model (e.g., Qwen 3.5 or Llama 3)
   - *Port:* Default local HTTP server on port `1234`
3. **[Qdrant Vector Database](https://qdrant.tech/)** 
   - *Port:* Default gRPC/REST ports (`6333`/`6334`)

---

## 🏗️ Building the Project

To build the entire solution, open a terminal in the root directory and run:

```bash
dotnet build EGPO.slnx
```

---

## 🏃‍♂️ Running the Experiments

We have provided a PowerShell script to automatically run the core experimental pipelines (Baseline, Information Gain, and Information Gain + Provenance).

Run the following command from the repository root:

```powershell
.\run_experiments.ps1
```

**What the script does:**
1. Starts the `Baseline` retrieval mode.
2. Starts the `IG` (Information Gain) retrieval mode.
3. Starts the `IG+Prov` (Information Gain + Provenance) retrieval mode.
4. Generates JSON metrics inside the `experiments/results/` folder.

If you prefer to run specific benchmarks manually, navigate to `src/EGPO.Pipeline` or `src/TCQRS.Benchmarks` and use standard `dotnet run` commands.

---

## 📂 Project Structure

- `src/TCQRS.Core/` - Core architectural data structures (Causal nodes, State vectors).
- `src/TCQRS.Evaluator/` - The Topological Resolver and GC-free buffer pool implementation.
- `src/EGPO.Pipeline/` - Main pipeline orchestrator for testing retrieval strategies.
- `src/EGPO.Retriever/` - Qdrant integration and Schema builders.
- `src/TCQRS.Benchmarks/` - Synthetic chaotic e-commerce event generators and performance profiling.
- `experiments/` - Output directory for LLM trace logs and JSON result metrics.

## 📄 License

This code is released under the MIT License. Please cite the accompanying paper if you use this repository for academic or commercial research.

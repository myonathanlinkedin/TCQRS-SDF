# Reproducibility Checklist: EGPO

To ensure the results presented in the manuscript can be verified, follow this checklist.

## 1. Environment Snapshot
- [ ] .NET Core 10/11 runtime version logged.
- [ ] Python dependencies listed in `requirements.txt`.
- [ ] Qdrant version (latest).
- [ ] Model GGUF hash/version captured.

## 2. Data Integrity
- [ ] Random seeds for shuffling and data selection are fixed ($S=42$).
- [ ] Retrieval snapshots saved as JSON in `/experiments/retrieval_snapshots/`.
- [ ] Pre-computed embeddings for datasets provided or script to re-generate included.

## 3. Configuration
- [ ] α (Time Decay) = 0.001.
- [ ] τ (Softmax Temperature) = 0.5.
- [ ] ε (Redundancy Threshold) = 0.8.
- [ ] Budget $B$ = 2048 tokens.

## 4. Execution Logs
- [ ] Full console output of the `EGPO.Pipeline` runs.
- [ ] Git commit hash recorded for every experiment run.
- [ ] Metadata including OS, CPU type, and execution time.

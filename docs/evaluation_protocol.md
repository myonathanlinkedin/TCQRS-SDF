# Evaluation Protocol: EGPO

## 1. Datasets
- **FEVER (Fact Extraction and VERification)**: Used to evaluate truthfulness and fact-grounding.
- **TruthfulQA**: Used to evaluate the model's resistance to hallucinations and common misconceptions.

## 2. Baselines
- **Top-K Retrieval**: standard RAG approach where the top $k$ nodes by cosine similarity are used until the token budget is full.
- **Random Context**: A control group to establish a performance floor.

## 3. Metrics
- **Hallucination Rate (HR)**: \% of responses containing claims not supported by the selected context.
- **Faithful Precision (FP)**: The overlap between tokens in the LLM response and the selected context nodes.
- **Entropy Efficiency (EE)**: $\frac{\Delta H}{\text{Total Tokens Used}}$. Higher is better.

## 4. LLM Configuration
- **Model**: `Qwen3.5-9B-OmniCoder-Claude-Polaris-GGUF`.
- **Temperature**: $\leq 0.3$ (to ensure consistency).
- **Max Tokens**: 512.

## 5. Procedure
1. Run $N=100$ queries for each dataset and each mode (Baseline, EGPO).
2. Save raw outputs and selected contexts.
3. Use a separate "Judge" model (e.g., Llama 3 70B or similar) to evaluate HR and FP.
4. Perform statistical significance tests (McNemar, Wilcoxon).

# Novelty Claims: EGPO

The Entropy-Governed Provenance Optimization (EGPO) module introduces several novel aspects to the literature of Graph-RAG and Context Selection:

1. **Information Gain Ratios for Context Selection**: Unlike traditional top-k or priority-based selection, EGPO selects nodes based on their marginal reduction in total candidate space entropy.
2. **Unified Provenance-Entropy Framework**: To our knowledge (as of Oct 2025), this is the first framework that mathematically integrates temporal decay and source reliability directly into a Shannon-entropy-based selector for RAG.
3. **Budget-Aware Entropy Optimization**: The greedy ratio approach ($\Delta H / Cost$) ensures optimal information density per token, which is superior to simple thresholding in long-context models.

## Comparison with State of the Art
- **Standard RAG**: Relies on independent similarity scores.
- **EGPO**: Relies on the state of the *set* of selected nodes, naturally penalizing redundancy.

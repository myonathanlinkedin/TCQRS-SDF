# Method Formalization: EGPO

## 1. Mathematical Objective
The goal of EGPO is to select a subset of nodes $S \subset C$ from a candidate set $C$ retrieved by a vector database, such that the selected context maximizes information gain under a token budget $B$.

$$ \max_{S \subset C} \Delta H = H(P_\emptyset) - H(P_S) $$
$$ \text{subject to } \sum_{i \in S} \text{tokens}(i) \leq B $$

## 2. Entropy Calculation
We define a probability distribution $P$ over the candidates based on their semantic similarity $r_i$ to the query $q$.

$$ p_i = \text{Softmax}(r'_i / \tau) = \frac{\exp(r'_i / \tau)}{\sum_j \exp(r'_j / \tau)} $$

Where:
- $r'_i$ is the adjusted relevance score.
- $\tau$ is the temperature (controls exploration vs. exploitation).

## 3. Provenance Adjustment
The base similarity $r_i$ is adjusted by temporal decay and source reliability:

$$ r'_i = r_i \cdot \phi(\Delta t) \cdot w_{rel} $$

- **Temporal Decay**: $\phi(\Delta t) = e^{-\alpha \Delta t}$.
- **Reliability**: $w_{rel} \in [0, 1]$.

## 4. Greedy Selection Algorithm
1. Initialize $S \leftarrow \emptyset$.
2. For candidate $c \in C \setminus S$:
   - Calculate candidate probability distribution $P_{S \cup \{c\}}$.
   - Apply redundancy penalty: $r'_{c} \leftarrow r'_{c} \cdot \prod_{s \in S} (1 - \text{sim}(c, s))$.
3. Select $c^*$ that maximizes $\frac{H(P_S) - H(P_{S \cup \{c\}})}{\text{tokens}(c)}$.
4. Update $S \leftarrow S \cup \{c^*\}$.
5. Repeat until budget $B$ is reached.

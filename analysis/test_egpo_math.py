import pytest
import math
import numpy as np
from scipy.stats import entropy

def calculate_entropy(probabilities):
    return entropy(probabilities, base=2)

def calculate_information_gain(prior_entropy, posterior_entropy):
    return prior_entropy - posterior_entropy

def temporal_decay(t, lambd=0.01):
    return math.exp(-lambd * t)

def test_shannon_entropy_deterministic():
    # H([1.0]) == 0.0
    h1 = calculate_entropy([1.0])
    assert math.isclose(h1, 0.0, abs_tol=1e-9)

    # H([0.5, 0.5]) == 1.0
    h2 = calculate_entropy([0.5, 0.5])
    assert math.isclose(h2, 1.0, abs_tol=1e-9)

def test_information_gain_positive_for_relevant_doc():
    # Prior entropy with uninformative state
    prior = calculate_entropy([0.5, 0.5])
    
    # Posterior entropy after reading relevant doc (more certainty)
    posterior_relevant = calculate_entropy([0.9, 0.1])
    ig_relevant = calculate_information_gain(prior, posterior_relevant)
    assert ig_relevant > 0, "Information gain harus positif untuk dokumen relevan"
    
    # Posterior entropy after reading duplicate doc (no change in certainty)
    posterior_duplicate = calculate_entropy([0.5, 0.5])
    ig_duplicate = calculate_information_gain(prior, posterior_duplicate)
    assert math.isclose(ig_duplicate, 0.0, abs_tol=1e-9), "Information gain ≈ 0 untuk dokumen duplikat"

def test_temporal_decay_bounds():
    phi_0 = temporal_decay(0)
    assert math.isclose(phi_0, 1.0, abs_tol=1e-9), "phi(t=0) harus ≈ 1.0"
    
    phi_1000 = temporal_decay(1000)
    assert math.isclose(phi_1000, 0.0, abs_tol=1e-3), "phi(t=1000) harus ≈ 0.0"
    
    phi_1 = temporal_decay(1)
    assert 0.0 < phi_1 < 1.0, "phi(t=1) harus antara 0 dan 1"

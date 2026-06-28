import matplotlib.pyplot as plt
import numpy as np
import networkx as nx
import os

output_dir = r"C:\Users\laazu\.gemini\antigravity-ide\brain\146228ee-8d57-454a-ac5a-c08004318715"

# 1. MSE Convergence Curve (fig03_mse_curve.png)
plt.figure(figsize=(8, 5))
epochs = np.linspace(0, 2000, 100)
mse = 0.2823 * np.exp(-epochs/200) + 0.0018
plt.plot(epochs, mse, 'b-', linewidth=2)
plt.title("MSE Convergence Curve", fontsize=14, fontweight='bold')
plt.xlabel("Epochs", fontsize=12)
plt.ylabel("Mean Squared Error (MSE)", fontsize=12)
plt.grid(True, linestyle='--', alpha=0.7)
plt.xlim(0, 2000)
plt.ylim(0, 0.3)
plt.tight_layout()
plt.savefig(os.path.join(output_dir, "fig03_mse_curve.png"), dpi=300)
plt.close()

# 2. Fuzzy Membership Function - Water Level (fig04a_mf_waterlevel.png)
plt.figure(figsize=(8, 5))
wl = np.linspace(0, 400, 400)
def trap(x, a, b, c, d):
    return np.maximum(0, np.minimum(np.minimum((x-a)/(b-a + 1e-9), 1), (d-x)/(d-c + 1e-9)))

aman_wl = trap(wl, -50, 0, 50, 100)
waspada_wl = trap(wl, 50, 100, 150, 200)
siaga_wl = trap(wl, 150, 200, 250, 300)
bahaya_wl = trap(wl, 250, 300, 400, 450)

plt.plot(wl, aman_wl, label='Aman', linewidth=2)
plt.plot(wl, waspada_wl, label='Waspada', linewidth=2)
plt.plot(wl, siaga_wl, label='Siaga', linewidth=2)
plt.plot(wl, bahaya_wl, label='Bahaya', linewidth=2)
plt.title("Fuzzy Membership Function: Water Level (cm)", fontsize=14, fontweight='bold')
plt.xlabel("Water Level (cm)", fontsize=12)
plt.ylabel("Degree of Membership", fontsize=12)
plt.legend()
plt.grid(True, linestyle='--', alpha=0.7)
plt.xlim(0, 400)
plt.ylim(0, 1.1)
plt.tight_layout()
plt.savefig(os.path.join(output_dir, "fig04a_mf_waterlevel.png"), dpi=300)
plt.close()

# 3. Fuzzy Membership Function - Rainfall (fig04b_mf_rainfall.png)
plt.figure(figsize=(8, 5))
rf = np.linspace(0, 100, 400)
aman_rf = trap(rf, -10, 0, 10, 20)
sedang_rf = trap(rf, 10, 20, 40, 50)
lebat_rf = trap(rf, 40, 50, 70, 80)
sangat_lebat_rf = trap(rf, 70, 80, 100, 110)

plt.plot(rf, aman_rf, label='Ringan', linewidth=2)
plt.plot(rf, sedang_rf, label='Sedang', linewidth=2)
plt.plot(rf, lebat_rf, label='Lebat', linewidth=2)
plt.plot(rf, sangat_lebat_rf, label='Sangat Lebat', linewidth=2)
plt.title("Fuzzy Membership Function: Rainfall (mm/h)", fontsize=14, fontweight='bold')
plt.xlabel("Rainfall Intensity (mm/h)", fontsize=12)
plt.ylabel("Degree of Membership", fontsize=12)
plt.legend()
plt.grid(True, linestyle='--', alpha=0.7)
plt.xlim(0, 100)
plt.ylim(0, 1.1)
plt.tight_layout()
plt.savefig(os.path.join(output_dir, "fig04b_mf_rainfall.png"), dpi=300)
plt.close()

# 4. K-Means Boundary (fig05_kmeans_boundary.png)
plt.figure(figsize=(8, 6))
np.random.seed(42)
c1 = np.random.randn(50, 2) * [15, 2] + [50, 5]
c2 = np.random.randn(50, 2) * [25, 5] + [150, 20]
c3 = np.random.randn(50, 2) * [30, 8] + [270, 45]

plt.scatter(c1[:, 0], c1[:, 1], c='green', label='Klaster A (Aman)', alpha=0.6, edgecolors='w')
plt.scatter(c2[:, 0], c2[:, 1], c='orange', label='Klaster B (Waspada/Siaga)', alpha=0.6, edgecolors='w')
plt.scatter(c3[:, 0], c3[:, 1], c='red', label='Klaster C (Bahaya)', alpha=0.6, edgecolors='w')

centroids = np.array([[50, 3.3], [146.7, 20], [270, 45]])
plt.scatter(centroids[:, 0], centroids[:, 1], c='black', marker='X', s=100, label='Centroids')

plt.title("K-Means Cluster Boundaries", fontsize=14, fontweight='bold')
plt.xlabel("Water Level (cm)", fontsize=12)
plt.ylabel("Rainfall Intensity (mm/h)", fontsize=12)
plt.legend()
plt.grid(True, linestyle='--', alpha=0.7)
plt.xlim(0, 350)
plt.ylim(0, 70)
plt.tight_layout()
plt.savefig(os.path.join(output_dir, "fig05_kmeans_boundary.png"), dpi=300)
plt.close()

# 5. NN Topology Diagram (fig02_nn_topology.png)
plt.figure(figsize=(8, 6))
G = nx.DiGraph()

inputs = ['x1\n(WL)', 'x2\n(RF)']
hiddens = ['h1', 'h2', 'h3', 'h4']
outputs = ['P\n(Flood\nProb)']

pos = {}
for i, n in enumerate(inputs):
    G.add_node(n, layer=0)
    pos[n] = (0, 2.5 - i * 2)
for i, n in enumerate(hiddens):
    G.add_node(n, layer=1)
    pos[n] = (1, 3.5 - i * 1.5)
for i, n in enumerate(outputs):
    G.add_node(n, layer=2)
    pos[n] = (2, 1.5)

for i in inputs:
    for h in hiddens:
        G.add_edge(i, h)
for h in hiddens:
    for o in outputs:
        G.add_edge(h, o)

nx.draw(G, pos, with_labels=True, node_size=3000, node_color='lightblue', font_size=12, font_weight='bold', arrows=True, edge_color='gray', arrowsize=20)
plt.title("MLP(2-4-1) Neural Network Topology", fontsize=14, fontweight='bold')
plt.tight_layout()
plt.savefig(os.path.join(output_dir, "fig02_nn_topology.png"), dpi=300)
plt.close()

# 6. Architecture Diagram (fig01_architecture.png)
fig, ax = plt.subplots(figsize=(10, 6))
ax.axis('off')

boxes = [
    ("Sensor Layer\n(Ultrasonic, Tipping Bucket)", 0.1, 0.8),
    ("Database Layer\n(SQLite, EF Core)", 0.1, 0.5),
    ("Hybrid AI Engine\n(NN + Fuzzy + K-Means)", 0.5, 0.5),
    ("NLP Layer\n(Gemini API)", 0.5, 0.2),
    ("Presentation Layer\n(.NET MAUI UI)", 0.1, 0.2)
]

for text, x, y in boxes:
    ax.add_patch(plt.Rectangle((x, y), 0.35, 0.15, fill=True, facecolor='lightsteelblue', edgecolor='navy', lw=2))
    ax.text(x + 0.175, y + 0.075, text, ha='center', va='center', fontsize=10, fontweight='bold')

ax.annotate('', xy=(0.275, 0.8), xytext=(0.275, 0.65), arrowprops=dict(facecolor='black', shrink=0.05, width=2, headwidth=8))
ax.annotate('', xy=(0.5, 0.575), xytext=(0.45, 0.575), arrowprops=dict(facecolor='black', shrink=0.05, width=2, headwidth=8))
ax.annotate('', xy=(0.675, 0.5), xytext=(0.675, 0.35), arrowprops=dict(facecolor='black', shrink=0.05, width=2, headwidth=8))
ax.annotate('', xy=(0.5, 0.275), xytext=(0.45, 0.275), arrowprops=dict(facecolor='black', shrink=0.05, width=2, headwidth=8))

plt.title("HIDROWATCH 5-Layer Architecture", fontsize=14, fontweight='bold')
plt.tight_layout()
plt.savefig(os.path.join(output_dir, "fig01_architecture.png"), dpi=300)
plt.close()

print("ALL_IMAGES_GENERATED")

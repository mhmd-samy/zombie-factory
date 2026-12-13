<div align="center">

# 🧟 Zombie Factory
### **Third-Person Zombie Survival Game**
**Survive 5 escalating zombie waves in an abandoned factory — built solo as a college project**

<p align="center">
  <img src="https://img.shields.io/badge/Unity-000000?style=for-the-badge&logo=unity&logoColor=white" alt="Unity" />
  <img src="https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white" alt="C#" />
</p>

<img src="screenshot.jpg" alt="Zombie Factory gameplay" width="720" />

---

</div>

## 📌 About
Zombie Factory is a third-person zombie survival game built in Unity for the Computer Animation course. You are trapped in an abandoned factory at night with a rifle and a headlamp. Survive all 5 waves to win — if your health reaches zero, the zombies win.

## ✨ Features
- **5 escalating waves** — more zombies every wave, with health and speed scaling.
- **3 zombie types** — Walker, fast Runner (wave 2+), and heavy Tank (wave 3+), each with its own model, health, speed, and damage.
- **Weapon upgrades** — damage, fire rate, and magazine size grow with every wave.
- **Explosive barrels** — shoot them to damage groups of zombies.
- **Pickups** — health and ammo dropped by zombies and placed around the factory.
- **Combo scoring** — chain kills for score multipliers, with a saved high score.
- **Full game UI** — Start, Pause, Win, and Lose screens, all in English.

## 🎮 Controls
| Key | Action |
| :--- | :--- |
| **WASD** | Move |
| **Mouse** | Aim |
| **Left Click** | Shoot |
| **R** | Reload |
| **Shift** | Sprint |
| **Space** | Jump |
| **Esc** | Pause |

## 🛠️ Tech Stack

<div align="center">

| Layer | Technologies |
| :--- | :--- |
| **Engine** | ![Unity](https://img.shields.io/badge/Unity_6-000000?style=flat-square&logo=unity&logoColor=white) |
| **Language** | ![C#](https://img.shields.io/badge/C%23-239120?style=flat-square&logo=csharp&logoColor=white) |
| **AI** | NavMesh pathfinding |
| **UI** | TextMeshPro |

</div>

## 📁 Project Structure

```
Scripts/
├── Combat/    # WeaponController, ExplosiveBarrel
├── Core/      # GameManager
├── Enemies/   # ZombieAI
├── Player/    # ThirdPersonController, ThirdPersonCamera
├── Systems/   # WaveManager, PickupItem
└── UI/        # UIManager
```

---

<div align="center">

**Mohamed Samy** — [github.com/mhmd-samy](https://github.com/mhmd-samy)

</div>

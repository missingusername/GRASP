# GRASP

Interactive Unity 3D spatial staging prototype for Digital Design Master Thesis (2026).

GRASP lets users walk around a 3D environment, draw custom greybox volumes, generate new 3D furniture assets from text prompts, attach visual descriptions to objects, place a virtual Render Camera, and synthesize AI-rendered images guided by the scene's depth map, color-coded segmentation map, and per-object tags via a local **ComfyUI** backend.

---

## System Requirements

- **OS:** Windows 10 / 11 (recommended for automatic Blender detection and ComfyUI Desktop)
- **GPU:** NVIDIA GPU with CUDA support — **12 GB+ VRAM recommended** (runs Z-Image-Turbo + ControlNet, SDXL Turbo, and Hunyuan 3D v2.1)
- **Disk Space:** ~25–30 GB free for AI model weights and Unity caches
- **Internet Connection:** Required for initial Unity package download, ComfyUI custom nodes, and first-run auto-download of `RMBG-2.0`

---

## Step 1: Install Required Software

1. **Unity Hub & Unity Editor `6000.3.4f1`**
   - Install [Unity Hub](https://unity.com/download) and install exact Editor version **`6000.3.4f1`**.
2. **ComfyUI**
   - Install [ComfyUI Desktop](https://www.comfy.org/download) (tested with ComfyUI **`0.22.3`**) or the standalone/portable ComfyUI distribution.
   - **Note on Developer Mode:** You do **not** need to enable ComfyUI's *Dev Mode*. The local HTTP API (`http://127.0.0.1:8188`) is active by default whenever ComfyUI is running, and all API-format workflows are already included in this repository.
3. **Blender (4.x or 5.x)**
   - Install [Blender](https://www.blender.org/download/) using the default Windows install path (`C:\Program Files\Blender Foundation\...`) or ensure `blender` is on your system `PATH`.
   - Unity invokes Blender headlessly (`Assets/Scripts/process_mesh.py`) to convert ComfyUI's generated `.glb` meshes into Unity-compatible `.fbx` files with smooth normals.

---

## Step 2: Install ComfyUI Custom Nodes

Install the following **6 custom node packs** via **ComfyUI Manager** (search by repository name) or by cloning them into `ComfyUI/custom_nodes/` and installing their `requirements.txt`, then **restart ComfyUI**:

| Custom Node Pack | Repository | Used By |
|---|---|---|
| **ComfyUI-Impact-Pack** | https://github.com/ltdrdata/ComfyUI-Impact-Pack | Scene rendering (`ToBasicPipe`, `ImpactKSamplerBasicPipe`, `ImpactCombineConditionings`) |
| **ComfyUI-Inspire-Pack** | https://github.com/ltdrdata/ComfyUI-Inspire-Pack | Scene rendering (`RegionalConditioningColorMask //Inspire`) |
| **ComfyUI-RMBG** | https://github.com/1038lab/ComfyUI-RMBG | 2D object generation (`RMBG`, `AILab_ColorInput`) |
| **ComfyUI-KJNodes** | https://github.com/kijai/ComfyUI-KJNodes | 3D model generation (`ImagePadKJ`) |
| **ComfyUI-Hunyuan3DWrapper** | https://github.com/kijai/ComfyUI-Hunyuan3DWrapper | 3D model generation (`MESHToTrimesh`, `TrimeshToMESH`) |
| **ComfyUI-GeometryPack** | https://github.com/PozzettiAndrea/ComfyUI-GeometryPack | 3D model generation (`GeomPackMeshFix`, `GeomPackRemeshBlender`) |

---

## Step 3: Download Required AI Models

Download the following **6 model files** and place them in your ComfyUI `models/` directory using the **exact filenames** listed below:

| Model File | Target Folder in `ComfyUI/` | Source (Hugging Face) | Used For |
|---|---|---|---|
| `z_image_turbo_bf16.safetensors` | `models/diffusion_models/` *(or `models/unet/`)* | [Comfy-Org/z_image_turbo](https://huggingface.co/Comfy-Org/z_image_turbo) | Scene image rendering |
| `qwen_3_4b.safetensors` | `models/text_encoders/` | [Comfy-Org/z_image_turbo](https://huggingface.co/Comfy-Org/z_image_turbo) | Scene text encoder |
| `ae.safetensors` | `models/vae/` | [Comfy-Org/z_image_turbo](https://huggingface.co/Comfy-Org/z_image_turbo) | Scene VAE |
| `Z-Image-Turbo-Fun-Controlnet-Union-2.1-lite-2602-8steps.safetensors` | `models/model_patches/` | [alibaba-pai/Z-Image-Turbo-Fun-Controlnet-Union-2.1](https://huggingface.co/alibaba-pai/Z-Image-Turbo-Fun-Controlnet-Union-2.1) | Depth ControlNet patch |
| `sd_xl_turbo_1.0_fp16.safetensors` | `models/checkpoints/` | [stabilityai/sdxl-turbo](https://huggingface.co/stabilityai/sdxl-turbo) | 2D single-object image batch |
| `hunyuan_3d_v2.1.safetensors` | `models/checkpoints/` | [Comfy-Org/Hunyuan-3D-2.1](https://huggingface.co/Comfy-Org/Hunyuan-3D-2.1) | Image-to-3D mesh generation |
| `RMBG-2.0` *(auto-downloaded)* | `models/RMBG/RMBG-2.0/` | Automatic on first run via `ComfyUI-RMBG` | Background removal for 2D objects |

Your `ComfyUI/models/` directory should look like this:

```text
ComfyUI/models/
├── checkpoints/
│   ├── hunyuan_3d_v2.1.safetensors
│   └── sd_xl_turbo_1.0_fp16.safetensors
├── diffusion_models/              # (or unet/)
│   └── z_image_turbo_bf16.safetensors
├── model_patches/
│   └── Z-Image-Turbo-Fun-Controlnet-Union-2.1-lite-2602-8steps.safetensors
├── text_encoders/
│   └── qwen_3_4b.safetensors
└── vae/
    └── ae.safetensors
```

*(Restart ComfyUI after placing the models so it indexes the new files.)*

---

## Step 4: Open & Run GRASP in Unity

1. **Get the project:**
   ```bash
   git clone https://github.com/missingusername/GRASP.git
   ```
   *(Or click **Code → Download ZIP** on GitHub and extract it.)*
2. **Open in Unity Hub:**
   - Click **Add → Add project from disk** and select the cloned `GRASP` folder.
   - Ensure the selected Editor version is **`6000.3.4f1`** and open the project.
   - The first launch will take a few minutes while Unity downloads packages from `Packages/manifest.json` and rebuilds `Library/`.
3. **Start ComfyUI:**
   - Launch ComfyUI and confirm the server is reachable at `http://127.0.0.1:8188`.
4. **Enter Play Mode:**
   - In Unity's Project window, open **`Assets/Scenes/PlayerScene.unity`**.
   - Press **Play**.
   - *Note:* `Assets/Furniture/ItemDatabase.asset` intentionally starts empty—use the **Tab** menu to draw 3D greybox cubes or AI-generate your own 3D furniture models from scratch.

---

## Controls

| Action | Input |
|---|---|
| Move / Look | `WASD` + Mouse |
| Open Spawn & Tools Menu (Draw Cube, AI Generate Furniture, Spawned Items) | `Tab` |
| Pick Up / Drop Object | `Left Click` |
| Push / Pull Held Object | `Mouse Scroll Wheel` |
| Rotate Held Object | Hold `Ctrl` + Move Mouse |
| Scale Held / Targeted Object | `Shift` + `Mouse Scroll Wheel` *(or `Numpad +` / `Numpad -`)* |
| Freeze Object in Place | `Right Click` |
| Attach / Edit Visual Description Tag | `F` |
| Delete Object or Tag | `Delete` or `Backspace` |
| Place / Move Render Camera | `Q` |
| Render Scene with ComfyUI | `R` |
| Toggle Generated Image Viewer | `V` |
| Close Active Menu / Viewer | `Esc` |

---

## Troubleshooting

- **"Could not reach ComfyUI server" / Connection refused:**
  - Verify ComfyUI is running and listening on port `8188` (`http://127.0.0.1:8188`).
  - If ComfyUI uses another port, update `comfyUIServerURL` on the `ComfyUIBridge` component in `PlayerScene.unity`.
- **ComfyUI returns a 400 error on render or 3D generation:**
  - Open the ComfyUI terminal/console log—it will name the exact missing custom node or missing model filename. Double-check the filenames in Step 3 and restart ComfyUI after installing any node pack or model.
- **3D model generation fails during FBX conversion:**
  - Confirm Blender is installed under `C:\Program Files\Blender Foundation\` (or on `PATH`). You can also set `blenderExecutablePath` manually on `ThreeDModelAIGenerator` in the Unity Inspector.
  - Ensure `Assets/FBX/Temp/` exists (included automatically via `.gitkeep`).
- **Out of GPU memory (CUDA OOM):**
  - Close other GPU-heavy applications. Switching between Hunyuan 3D and Z-Image-Turbo can occupy significant VRAM—if needed, click **Free model and node cache** in ComfyUI or restart ComfyUI.
- **More technical details:**
  - See [SYSTEMS_DOCUMENTATION.md](SYSTEMS_DOCUMENTATION.md) for an architectural overview of the Unity scripts and data pipelines.

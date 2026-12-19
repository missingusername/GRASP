# VR Scene Constructor - Comprehensive Technical Architecture & Systems Documentation

## 1. Project Vision & Core Goal

The **VR Scene Constructor** is a visual, direct-manipulation 3D spatial interface built in Unity. It serves as an intuitive 3D staging environment where users can walk around inside a scene, position furniture, create custom greybox geometry, and place a dedicated render camera to define a composition.

### How Guided AI Generation Works:
1. **Direct Spatial Manipulation & Tagging**:
   - The user places objects (pre-made furniture, greybox cubes, or AI-generated 3D models).
   - The user attaches floating visual descriptions ("taggable" metadata) to specific objects describing how they should look in the final AI render.
2. **Camera Positioning**:
   - The user places a secondary **Render Camera** (Q key) to establish the viewport/composition for the final render.
3. **Dual Map Capture & Guided ComfyUI Synthesis**:
   - When rendering (R key), the system captures a "secret" background snapshot consisting of:
     a) **Secondary Color Map (`render_output.png`)**: A flat, color-coded segmentation pass where each object receives a unique hex color identifier (`_SecondaryColor_`).
     b) **Depth Map (`depth_output.png`)**: A grayscale depth representation of the scene from the camera's perspective.
     c) **Structured Prompt JSON (`scene_prompt.json`)**: Contains object tags, descriptions, color hex IDs, and the overall scene prompt.
   - All captured maps and metadata are automatically forwarded over HTTP to a local **ComfyUI** server (`http://127.0.0.1:8188`). ComfyUI uses these spatial maps and descriptions as precise structural control signals to synthesize a final AI image matching the user's exact composition.

---

## 2. Architecture & Key Subsystems

### A. Player Interaction & Direct Manipulation
- **Primary Script**: `Assets/Scripts/Interaction/PlayerInteraction.cs`
- **Responsibilities**:
  - **Pickup & Drag (Left Click)**: Picks up interactable objects, keeping them held in front of the player.
  - **Distance Control (Scroll Wheel)**: Pushes or pulls the held object closer or farther away.
  - **Global Rotation (Ctrl + Mouse Movement)**: Rotates held objects around world Y-axis and camera right vector while locking player look controls (`playerController.canLook = false`).
  - **Object Freezing (Right Click / M2)**: Freezes an object in place mid-air.
  - **Object Scaling (Shift + Scroll Wheel / Numpad +/- / Keyboard +/-)**: Smoothly scales held or targeted objects up/down within configured bounds (`minScale: 0.05`, `maxScale: 20.0`). Designed specifically to be layout-independent on **Danish / ISO Nordic keyboards**.
  - **Tagging (F Key)**: Opens the description UI billboard to attach or edit visual descriptions on objects tagged as `taggable`.
  - **Deletion (Delete / Backspace)**: Removes attached description billboards or destroys targeted objects.
  - **Scene Export (R Key)**: Triggers render capture, depth map generation, JSON export, and ComfyUI forwarding.

### B. 3D Greyboxing / Custom Cube Tool
- **Primary Script**: `Assets/Scripts/Interaction/CubeDrawer.cs`
- **Responsibilities**:
  - Activated via the "Draw Cube" tool button in the Tab menu.
  - Allows players to click, drag, and draw custom 3D greybox cubes in real-time in the scene.
  - Automatically initializes created cubes with `FurnitureObject`, `TaggableObject`, and unique secondary colors.

### C. Secondary Color & Depth Rendering Pipeline
- **Primary Scripts**:
  - `Assets/Scripts/Features/RenderCameraManager.cs`
  - `Assets/Scripts/Features/PromptExporter.cs`
- **Responsibilities**:
  - **Render Camera (`RenderCameraManager.cs`)**: Places a secondary camera (Q key) assigned to a custom renderer (`SecondaryCameraRenderer.asset`) and material (`SecondaryColorMaterial.mat`).
  - **Color-Coded Pass**: Uses `MaterialPropertyBlock` to inject `_SecondaryColor_` per instance, producing a clean color-blocked segmentation map (`render_output.png`).
  - **Linear / Logarithmic Depth Pass**: Captures 24-bit camera depth, converts non-linear Z-depth into normalized grayscale, and exports high-precision depth images (`depth_output.png`).

### D. ComfyUI Integration & AI Features
- **Primary Scripts**:
  - `Assets/Scripts/Features/ComfyUIBridge.cs`: Core HTTP client (`UnityWebRequest`) communicating with local ComfyUI API (`http://127.0.0.1:8188`). Handles prompt payloads, queue/history polling, image downloading, and status updates.
  - `Assets/Scripts/Features/SingleObjectAIGenerator.cs`: Triggers 2D batch generation of 4 furniture variations using SDXL/turbo workflow (`blank_background_sdxlturbo.json`).
  - `Assets/Scripts/Features/ThreeDModelAIGenerator.cs`: Pipeline for generating 3D furniture models from 2D images:
    - Runs Hunyuan 3D v2.1 workflow (`image to 3D workflow.json`).
    - Downloads GLB output mesh.
    - Runs `process_mesh.py` via Blender CLI to convert mesh to FBX format in `Assets/FBX/AI Generated/`.
    - Imports FBX into Unity with **180° smoothed normals** and attaches convex `MeshCollider`.
    - Saves persistent thumbnail icon PNG assets in `Assets/Furniture/AI Generated/` with `SpriteImportMode.Single`.
    - Marks `ItemDatabase.asset` dirty and saves to disk so AI furniture entries and icons persist across Play Mode sessions.

### E. Dynamic Prompt Presets & Auto-Generated UI
- **Primary Scripts**:
  - `Assets/Scripts/ScriptableObjects/PromptPresetDatabase.cs`: ScriptableObject asset (`Create -> Scene Constructor -> Prompt Preset Database`) defining prompt categories ("artstyle", "location", "time", "lighting") and options ("photorealistic", "outside", "day").
  - `Assets/Scripts/UI/PromptPresetUIBuilder.cs`: Dynamically generates labeled UI dropdown controls for each category in `PromptPresetDatabase`. Formats overall prompt strings (e.g. `"artstyle: photorealistic, location: outside, time: day"`) and updates `PromptExporter.overallSceneVibe`.

### F. Item & Spawner Management
- **Primary Scripts**:
  - `Assets/Scripts/UI/ObjectSpawner.cs`
  - `Assets/Scripts/ScriptableObjects/ItemDatabase.cs`
  - `Assets/Scripts/ScriptableObjects/ColorDatabase.cs`
- **Responsibilities**:
  - Populates the Tab spawner menu with tool buttons ("Draw Cube", "AI Generate Furniture") and furniture items from `ItemDatabase`.
  - Exposes `drawCubeIcon` and `aiGenerateIcon` fields in Unity Inspector for tool icon customization.
  - Assigns unique secondary colors from `ColorDatabase` upon object instantiation.

---

## 3. Data Flow Overview

### A. Scene Generation Pipeline (Pressing 'R')
```
1. Player presses R
   ↓
2. PlayerInteraction calls PromptExporter.ExportSceneData()
   ↓
3. Render Camera captures:
   a) Secondary Color Segmentation Map -> Assets/AI Assets/render_output.png
   b) Linear/Logarithmic Depth Map    -> Assets/AI Assets/depth_output.png
   ↓
4. PromptExporter queries PromptPresetUIBuilder & TaggableObjects:
   - Formats categories & options -> overallPrompt
   - Collects hex colors + descriptions -> items list
   - Exports JSON -> Assets/AI Assets/scene_prompt.json
   ↓
5. ComfyUIBridge sends payload to http://127.0.0.1:8188/prompt
   ↓
6. Polling loop updates real-time status on statusBanner UI (elapsed seconds)
   ↓
7. Generated AI image is downloaded & displayed in-game (GeneratedImageDisplay, Press 'V')
```

### B. AI Furniture Generation Pipeline
```
1. Player opens Tab menu -> Clicks "AI Generate"
   ↓
2. AIFurnitureUIManager prompts user for prompt text
   ↓
3. SingleObjectAIGenerator sends batch request -> ComfyUI generates 4 image variations
   ↓
4. Player selects favorite image variation
   ↓
5. ThreeDModelAIGenerator sends request -> ComfyUI executes "image to 3D workflow.json"
   ↓
6. Raw GLB mesh downloaded -> process_mesh.py converts to Assets/FBX/AI Generated/AIFurniture_<timestamp>.fbx
   ↓
7. Unity imports FBX with 180° smooth normals & convex MeshCollider -> Assets/Furniture/AI Generated/AIFurniture_<timestamp>.prefab
   ↓
8. Thumbnail saved to Assets/Furniture/AI Generated/AIFurniture_<timestamp>_icon.png (SpriteMode: Single)
   ↓
9. Added to ItemDatabase.asset & saved to disk -> Appears in Tab furniture menu
```

---

## 4. Key Input Bindings (ISO Nordic / Danish Keyboard Compatible)

| Input | Action | Notes / Implementation |
|---|---|---|
| **WASD** | Move player | Standard movement |
| **Space** | Jump | Standard physics jump |
| **Tab** | Open / close spawner menu | Toggles `menuPanel` visibility & unlocks cursor |
| **Left Click** | Pick up / drop object | Holds object at `currentHoldDistance` |
| **Right Click (M2)** | Freeze held object in place | Garry's mod style freeze |
| **Ctrl + Mouse Look** | Rotate held object | Disables camera look while rotating |
| **Scroll Wheel** | Push / pull held object distance | Clamped between min/max hold distance |
| **Shift + Scroll Wheel** | **Scale object up / down** | Layout-independent scaling for Danish/ISO Nordic keyboards |
| **Numpad + / -** | **Scale object up / down** | Keyboard fallback for scaling |
| **F** | Add / edit visual description tag | Spawns floating billboard facing player |
| **Delete / Backspace** | Delete description tag or object | Looks at billboard/object |
| **Q** | Place Render Camera | Positions render camera at player transform |
| **R** | Export scene & render in ComfyUI | Captures color map + depth map + JSON & sends to ComfyUI |
| **V** | Toggle AI generated image preview | Toggles `GeneratedImageDisplay` UI canvas |

---

## 5. Directory & Asset Layout

```
Assets/
├── AI Assets/                     # AI generation workspace
│   ├── image to 3D workflow.json  # ComfyUI 3D Hunyuan v2.1 workflow
│   ├── blank_background_sdxlturbo.json # 2D image variation workflow
│   ├── render_output.png          # Color segmentation snapshot
│   ├── depth_output.png           # Grayscale depth snapshot
│   └── scene_prompt.json          # Exported scene prompt metadata
├── FBX/
│   ├── AI Generated/              # Permanent AI-generated FBX models
│   └── Temp/                      # Downloaded raw GLB meshes
├── Furniture/
│   ├── AI Generated/              # Generated prefabs & thumbnail PNG icons
│   ├── ItemDatabase.asset         # ScriptableObject list of spawnable items
│   └── ColorDatabase.asset        # ScriptableObject list of available secondary colors
├── Prefabs/                       # Prefabs (Player, Render Camera, UI elements)
├── Scripts/
│   ├── Features/                  # ComfyUIBridge, ThreeDModelAIGenerator, SingleObjectAIGenerator, PromptExporter, RenderCameraManager
│   ├── Interaction/               # PlayerInteraction, FurnitureObject, TaggableObject, CubeDrawer, InteractableObject
│   ├── ScriptableObjects/         # ItemDatabase, ColorDatabase, PromptPresetDatabase
│   ├── UI/                        # ObjectSpawner, AIFurnitureUIManager, PromptPresetUIBuilder, DescriptionTag, DescriptionInputManager, GeneratedImageDisplay
│   └── process_mesh.py            # Blender CLI script for GLB to FBX conversion
└── UI/                            # Icons, materials, button prefabs
```

---

## 6. Guidelines for Future AI & Developer Iterations

1. **Keyboard Layout Compatibility**: Always use layout-independent bindings (`Shift + Scroll`, `Numpad`, or standard virtual key codes) to maintain compatibility with Danish / ISO Nordic keyboards.
2. **Asset Persistence**: When generating dynamic assets (icons, prefabs, scriptable objects) at runtime in Unity Editor, always set `importer.spriteImportMode = SpriteImportMode.Single`, mark ScriptableObjects dirty (`EditorUtility.SetDirty`), and call `AssetDatabase.SaveAssets()` so assets persist across Play Mode restarts.
3. **FBX Normals**: Ensure all imported FBX models maintain `180°` smooth normals via Unity `ModelImporter` and `poly.use_smooth = True` in `process_mesh.py`.
4. **ComfyUI JSON Output Parsing**: When parsing ComfyUI history API JSON responses for generated files (GLB, PNG), extract `subfolder` and `type` specifically from the dictionary context block surrounding the filename match to avoid 404 download errors.

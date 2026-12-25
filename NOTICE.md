# AI-made content and tools

Emberveil is a hobby project. Much of its art was made with AI tools and then changed by code.

- **Heroes, minions, monsters, the boss, weapons and the big oak** (`Assets/_Game/Art/Heroes`, `Tools/hero3d/results`): the 3D models are machine-generated from machine-generated pictures. Shapes: [VecShape](https://huggingface.co/wushuang98/VecShape) with Direct3D-V3 1.1. Colours: [TRELLIS.2](https://huggingface.co/microsoft/TRELLIS.2-4B) by Microsoft. Skeletons, animations and phone versions: the scripts in `Tools/hero3d` and `Assets/_Game/Editor`.
- **Character pictures and ground paintings** (`Tools/hero3d/pictures`, `Tools/world3d`): drawn by an AI image generator.
- **Sounds**: made by code in `Tools/make_audio.py`.

VecShape builds on code from Tencent's [FlashVDM](https://github.com/Tencent-Hunyuan/FlashVDM), which has its own community licence. That licence does not cover the European Union, the United Kingdom or South Korea. Read it before you use the generated models.

None of these models or their code are part of this repository; only their results are.

Fonts are under the SIL Open Font License; its text is next to them.

"""Empty stand-in: TRELLIS.2 imports this name at load time, but this job never uses NVIDIA's nvdiffrast."""
def __getattr__(name):
    raise RuntimeError(f"nvdiffrast.{name} is not available on purpose; use uvraster.py")

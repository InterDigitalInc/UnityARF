# UnityARF

![Unity 6000+ and URP recommended](https://img.shields.io/badge/Unity-6000.0%2B-brightgreen)

Unity package for importing Avatar Representation Format (.arf) assets.

Specification: MPEG-I Part 39, Avatar Representation Format, https://www.mpeg.org/standards/MPEG-I/39/

This version respects the standard defined during MPEG meeting 155.

# Installation

**WARNING:** Ensure that Git is installed with LFS (https://git-lfs.com/). 
If not, the dynamic library files (.dll, .so, .dylib, ...) will not be downloaded.

1. Open `Window > Package Manager`
2. Click <kbd>+</kbd>
3. Select <kbd>Add Package from git URL</kbd>
4. Paste
   ```
   https://github.com/InterDigitalInc/UnityARF.git
   ```
5. Click <kbd>Add</kbd>.

# Gaussian Splatting (Optional)

To enable Gaussian Splatting install the following packages:

1. https://github.com/netpyoung/unity.webp.git?path=unity_project/Assets/unity.webp#0.3.22
2. https://github.com/arloopa/UnitySplats.git#v1.2.0

# Supported Platforms

* Windows 11 / x86_64
* MacOSX 11 / ARM64
* MacOSX 11 / x86_64
* Ubuntu 24.04 / x86_64
* Android 21 / ARMv7
* Android 21 / ARM64v8
* Android 21 / x86_64

# License

Creation Commons Attribution-NonCommercial 4.0 International
 - CC BY-NC 4.0
 - https://creativecommons.org/licenses/by-nc/4.0/deed.en

# Third-Party licenses

- arfcodec 1.1.0: MPEG Avatar Representation Format Library
  - CC BY-NC 4.0, https://creativecommons.org/licenses/by-nc/4.0/deed.en
  - https://git.mpeg.expert/MPEG/Systems/SceneDescription/arf/software/arfcodec.git#1.1.0

- zlib 1.3.1: A Massively spiffy yet delicately unobtrusive compression library
  - zlib Licence, https://zlib.net/zlib_license.html
  - https://zlib.net/zlib-1.3.1.tar.gz

- bzip2 1.0.8: A freely available, patent-free data compressor
  - bzip2 Licence, https://sourceware.org/bzip2/
  - https://sourceware.org/pub/bzip2/bzip2-1.0.8.tar.gz

- zstd 1.5.7: A fast lossless compression algorithm
  - BSD-3 Licence, https://github.com/facebook/zstd/blob/dev/LICENSE
  - https://github.com/facebook/zstd/releases/download/v1.5.7/zstd-1.5.7.tar.gz

- libzip 1.11.4: A C library for reading, creating, and modifying zip archives
  - BSD-3 Licence, https://libzip.org/license/
  - https://libzip.org/download/libzip-1.11.4.tar.gz

- libpng 1.6.50: The free reference library for reading and writing PNGs
  - PNG Reference Library License version 2, https://www.libpng.org/pub/png/src/libpng-LICENSE.txt
  - https://sourceforge.net/projects/libpng/files/libpng16/1.6.50/libpng-1.6.50.tar.gz

- libjpeg-turbo 3.1.1: A JPEG image codec that uses SIMD instructions
  - IJG or BSD-3 Licence, https://github.com/libjpeg-turbo/libjpeg-turbo/blob/main/LICENSE.md
  - https://github.com/libjpeg-turbo/libjpeg-turbo/releases/download/3.1.1/libjpeg-turbo-3.1.1.tar.gz

- onnxruntime 1.30.1:
  - MIT License, https://github.com/microsoft/onnxruntime/LICENSE
  - https://github.com/microsoft/onnxruntime

- unity.webp 0.3.22:
  - MIT Licence, https://github.com/netpyoung/unity.webp/blob/master/unity_project/Assets/unity.webp/LICENSE.md
  - https://github.com/netpyoung/unity.webp.git?path=unity_project/Assets/unity.webp#0.3.22

- UnitySplats 1.2.0: cross-platform Unity 6 package for importing, loading, and rendering 3D Gaussian Splatting (3DGS) 
  - MIT Licence, https://github.com/arloopa/UnitySplats/blob/main/LICENSE.md 
  - https://github.com/arloopa/UnitySplats.git#v1.2.0
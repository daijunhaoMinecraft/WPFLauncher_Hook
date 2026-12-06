# 第三方组件声明

本项目包含或改编了以下第三方组件。完整的分发以各自的上游许可证为准。

## 4399-captcha（MIT）

- 项目：https://github.com/guiwow1337/4399-captcha
- 使用范围：`Mcl.Core/Dotnetdetour/Features/Authentication/Captcha` 中的 C# 验证码识别器
  （改编自 `matcher.c`），以及由 `templates.h` 生成的
  `Mcl.Core/Resources/Captcha/templates.json`。

```
MIT License

Copyright (c) [2026] [_zrs]

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Wintun（WireGuard LLC，Prebuilt Binaries License）

- 项目：https://www.wintun.net/
- 许可证：https://github.com/WireGuard/wintun/blob/master/prebuilt-binaries-license.txt
- 使用范围：`Mcl.Core/Resources/Native/wintun.dll`（0.14.1 x86，未修改的上游签名二进制，
  作为嵌入资源随插件分发）。插件只通过 `wintun.h` 中公开的 API 调用该 DLL。

# HUTB期末复习

> 个人贡献的离线复习工具，非学校官方应用。

Android **1.1.1 / code 3** 与 Windows **1.0.0 x64** 共用同一冻结题库：**8,588 道题**、32 个课程分类；共由 129 份来源资料整理。
- 已有原资料答案 **6,194 道**；非官方参考 **2,363 道**（其中明确标注 AI 参考 1,968 道、其他非官方参考 395 道），建议手动核查，不能当作官方标准答案。原题待核 **31 道**，缺失内容不猜补。
- 题目、必要配图及参考答案均内置于应用，可完全离线刷题，无需联网下载题目。
- 支持按课程、题型筛选及自评，题目实际答案来源清晰标记；有缺损的题明确提示。自动判分仅适用于经核定允许的题目（4,630 道）。

## 获取应用

- [Android APK](https://github.com/kxdyh/hutb/releases/download/hutb-study-20261224-v1.1.1/HUTB_Study_Android.apk) · 56,625,819 字节
- [Windows x64 安装程序](https://github.com/kxdyh/hutb/releases/download/hutb-study-20261224-v1.1.1/HutbStudy-Setup-1.0.0.exe) · 109,135,363 字节
- [统一冻结题库（构建输入）](https://github.com/kxdyh/hutb/releases/download/hutb-study-20261224-v1.1.1/question_bank.json.gz)

## 真实界面预览

两端各展示首页、AI参考答案和原资料答案。以下图片为最终数据版实测渲染，Android若使用模拟手机视窗会明确标注；不是虚构效果图。

| 平台与捕获方式 | 首页 | AI参考答案 | 原资料答案 |
| --- | --- | --- | --- |
| Android（最终前端实际无头手机视窗，非真机截图） | ![Android首页](./screenshots/Android-首页.png) | ![AndroidAI参考答案](./screenshots/Android-AI参考答案.png) | ![Android原资料答案](./screenshots/Android-原资料答案.png) |
| Windows（最后正式EXE原生WPF实测渲染） | ![Windows首页](./screenshots/Windows-首页.png) | ![WindowsAI参考答案](./screenshots/Windows-AI参考答案.png) | ![Windows原资料答案](./screenshots/Windows-原资料答案.png) |

## 构建与校验

源代码只包含两端实际白名单文件、许可证及构建脚本，不包含个人签名密钥、构建缓存、内部审核记录或本地私有文件。按各端 README 操作。

- [Android 构建说明](./Android/README.md)
- [Windows 构建说明](./Windows/README.md)

| 产物 | SHA-256 |
| --- | --- |
| HUTB_Study_Android.apk | `00498c54c76b3c3e6dae6587b10d5e457003a84ef3c037bc3a6503c4f4c6932b` |
| HutbStudy-Setup-1.0.0.exe | `b6258d9452db89292530cbf45fada53c430c454f1eb7be902c233fcc0ca6fddd` |
| question_bank.json.gz | `42a6f3f8ad01e7f5f7735cff5045a96c84b67abd669caadf9e4cf3c3785db939` |
| 解压后原始数据 | `38de15e4caa001643d9dee0aef36b02aab2c893d4bafcedd9a8d95ee9ebf44d6` |

## 使用说明

复习资料仅用于学习交流。原资料答案未经校方认证，AI 参考可能有误；以任课教师、正式教材以及课程实际要求为准。版权、隐私或准确性问题可通过仓库 Issue 反馈。

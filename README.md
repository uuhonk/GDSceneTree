# GDSceneTree
# Godot Scene Node Tree Source Generator

一个用于 **Godot C#** 的 **Source Generator**，  
通过解析 `.tscn` 文件，在 **编译期** 为场景生成**类型安全的节点引用代码**，减少手写 `GetNode()`、路径字符串和运行时错误。

---

A **C# Source Generator for Godot**,  
which parses `.tscn` files at **compile time** and generates **strongly-typed scene node references**, eliminating manual `GetNode()` calls and string-based paths.


## Features / 功能特性

- 🧩 编译期解析 `.tscn` 文件
- 🔒 类型安全的节点引用
- 🚫 减少运行时节点路径错误
- ⚡ 无运行时反射、无性能开销
- 🎮 专为 Godot C# 设计

---

- 🧩 Parse .tscn files at compile time
- 🔒 Type-safe scene node references
- 🚫 Reduce runtime errors caused by node path strings
- ⚡ No runtime reflection, zero runtime overhead
- 🎮 Designed specifically for Godot C#

---

## Installation / 安装

通过 NuGet 引用该库（Source Generator 会自动生效）：

---

Reference the package via NuGet (the Source Generator will be activated automatically):

```bash
dotnet add package UUHonk.GDSceneTree
```

## Setup / 项目配置
- 在 .csproj 中显式包含 .tscn 文件
- 由于 Source Generator 无法自动发现非 C# 文件，
- 你**必须**手动将 .tscn 文件加入 AdditionalFiles：

---
- Explicitly include .tscn files in your .csproj
- Since Source Generators cannot automatically discover non-C# files,
- you must manually add .tscn files to AdditionalFiles:

```xml
<ItemGroup>
  <AdditionalFiles Include="**/*.tscn" />
</ItemGroup>
```
> ⚠️ 如果未包含任何 .tscn 文件，将导致生成失败。

> ⚠️ If no .tscn files are included, code generation will fail. 


## Usage / 使用方式

使用 SceneNodeTreeAttribute 标记在任何继承自 Godot.Node 的类上：

---

Apply SceneNodeTreeAttribute to any class that inherits from Godot.Node:


```csharp
[SceneNodeTree]
public partial class MainScene : Node
{
}
```

SceneNodeTreeAttribute Constructor

```csharp
SceneNodeTreeAttribute(string tscnFilePath = "")
```
- tscnFilePath（可选）：
  - 指定时：使用给定的 .tscn 文件
  - 未指定时：使用与该 C# 文件 同名、同目录 的 .tscn 文件
---
- tscnFilePath (optional)
  - When specified: the given .tscn file will be used
  - When not specified: a .tscn file with the same name and in the same directory as the C# file will be used

Example / 示例:
```csharp
[SceneNodeTree("scenes/Main.tscn")]
public partial class MainScene : Node
{
}
```

Assess Node by `Refs.XX`

```csharp
[SceneNodeTree]
public partial class MainScene : Node
{
  public override void _Ready() 
  {
    Refs.TitleText.Text = "Some Text";
  }
}

```


## Diagnostic / 错误码说明

| Error Code | Description (EN)                                    | 描述 (中文)                     |
| ---------- | --------------------------------------------------- | --------------------------- |
| GDST1001   | No `.tscn` files were found                         | 未找到任何 `.tscn` 文件            |
| GDST1002   | Specified `.tscn` file not found                    | 未找到指定的 `.tscn` 文件           |
| GDST1003   | No `.tscn` file matching the C# file name was found | 未找到与当前 C# 文件同名的 `.tscn` 文件  |
| GDST1004   | Failed to parse `.tscn` file                        | `.tscn` 文件解析失败              |
| GDST1006   | Unknown `PackedScene` node type                     | 遇到未知的 `PackedScene` 节点类型    |
| GDST1010   | Backslashes are not allowed in `.tscn` file paths   | 指定的 `.tscn` 路径中不允许使用反斜杠 `\` |



## Notes / 注意事项
- .tscn 路径必须使用 正斜杠 /
- 该生成器 仅在编译期工作
- 生成的代码为 partial class，不会影响你的运行时代码
- 推荐将生成的节点引用用于 _Ready() 之后的逻辑

--- 
- .tscn paths must use forward slashes (/)
- The generator runs only at compile time
- Generated code is emitted as a partial class and does not affect your runtime logic
- It is recommended to use the generated node references after _Ready()


## License
MIT License
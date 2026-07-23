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

### 自定义节点引用变量名 / Custom Node Refs Variable Name

默认生成的节点引用通过 `Refs` 访问。你可以通过 `.csproj` 配置自定义该变量名：

---

By default, node references are accessed via `Refs`. You can customize this variable name in your `.csproj`:

```xml
<PropertyGroup>
  <GDSceneTreeNodeRefsVar>Nodes</GDSceneTreeNodeRefsVar>
</PropertyGroup>
<ItemGroup>
  <CompilerVisibleProperty Include="GDSceneTreeNodeRefsVar" />
</ItemGroup>
```

> 上述配置会将变量名从 `Refs` 改为 `Nodes`，之后通过 `Nodes.XX` 访问节点。

> The above config changes the variable name from `Refs` to `Nodes`, so nodes are accessed via `Nodes.XX`.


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

Access Node by `Refs.XX` (variable name is customizable via `GDSceneTreeNodeRefsVar`, default: `Refs`)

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

### ScenePathsMap — 场景路径映射 / Scene Paths Map

使用 `ScenePathsMapAttribute` 标记一个类，可以自动收集所有 `[SceneNodeTree]` 标记的类的 `.tscn` 路径，  
生成强类型的 `PathData<T>` 字段和一个 `Type → Path` 的字典，方便场景资源管理和动态加载。

---

Apply `ScenePathsMapAttribute` to a class to automatically collect `.tscn` paths from all `[SceneNodeTree]`-marked classes,  
generating strongly-typed `PathData<T>` fields and a `Type → Path` dictionary for scene resource management and dynamic loading.

```csharp
ScenePathsMapAttribute(string baseDir = "", string dictName = "Dictionary")
```

- `baseDir`（可选）：只收集该目录下的场景；留空则收集所有场景
- `dictName`（可选）：生成的字典名称，默认为 `Dictionary`, 如果为空则不生成字典

---

- `baseDir` (optional): Only collect scenes under this directory; empty means all scenes
- `dictName` (optional): Name of the generated dictionary, defaults to `Dictionary`, skip generation if empty

Example / 示例:

```csharp
[ScenePathsMap("scenes/", "SceneMap")]
public partial class SceneRegistry
{
}
```

生成的代码 / Generated code:

```csharp
partial class SceneRegistry
{
  public static readonly global::GDSceneTree.PathData<MainScene> MainScene = new("res://scenes/MainScene.tscn");
  public static readonly global::GDSceneTree.PathData<GameScene> GameScene = new("res://scenes/GameScene.tscn");
  // ... more scenes ...

  public static readonly global::System.Collections.Generic.IReadOnlyDictionary<global::System.Type, string> SceneMap = new global::System.Collections.Generic.Dictionary<global::System.Type, string>()
  {
    { typeof(MainScene), "res://scenes/MainScene.tscn" },
    { typeof(GameScene), "res://scenes/GameScene.tscn" },
    // ... more scenes ...
  };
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
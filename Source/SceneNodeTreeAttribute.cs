using System;

namespace GDSceneTree;

[AttributeUsage(AttributeTargets.Class)]
public class SceneNodeTreeAttribute : Attribute
{
  public SceneNodeTreeAttribute(string tscnFilePath = "")
  { }
}
using System;

namespace GDSceneTree;

[AttributeUsage(AttributeTargets.Class)]
public class ScenePathsMapAttribute : Attribute
{
  public string BaseDir;
  public ScenePathsMapAttribute(string baseDir = "")
  {
    BaseDir = baseDir;
  }
}
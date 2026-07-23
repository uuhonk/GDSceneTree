namespace GDSceneTree;

public readonly struct PathData<T>
{
  public static implicit operator string(PathData<T> data) => data.Path;
  public readonly string Path;
  public PathData(string path)
  {
    Path = path;
  }
  public string GetPath() => Path;
}
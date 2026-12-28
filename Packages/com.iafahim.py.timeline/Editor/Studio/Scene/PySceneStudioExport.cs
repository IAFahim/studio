namespace Py.Timeline
{
    public sealed class PySceneStudioExport : Studio.Authoring.IJsonExport
    {
        public string Id => "com.iafahim.py.timeline.scene";
        public string DisplayName => "Py Scene World";
        public bool CanExport => PySceneJson.CanExport;
        public void Write(string directory) => PySceneJson.Write(directory);
    }
}

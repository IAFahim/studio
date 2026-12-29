namespace Py.Timeline
{
    public sealed class PyTimelineStudioExport : Studio.Authoring.IJsonExport
    {
        public string Id => "com.iafahim.py.timeline";
        public string DisplayName => "Py Physics Timeline";
        public bool CanExport => PyTimelineJson.CanExport;
        public void Write(string directory) => PyTimelineJson.Write(directory);
    }
}

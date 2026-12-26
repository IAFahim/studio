namespace Studio.Authoring
{
    public interface IJsonExport
    {
        string Id { get; }
        string DisplayName { get; }
        bool CanExport { get; }
        void Write(string directory);
    }
}

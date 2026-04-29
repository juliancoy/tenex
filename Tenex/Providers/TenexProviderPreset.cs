public class TenexProviderPreset
{
    public readonly string Name;
    public readonly string Endpoint;
    public readonly string DefaultModel;
    public readonly bool RequiresAuthorization;

    public TenexProviderPreset(string name, string endpoint, string defaultModel, bool requiresAuthorization)
    {
        Name = name;
        Endpoint = endpoint;
        DefaultModel = defaultModel;
        RequiresAuthorization = requiresAuthorization;
    }
}

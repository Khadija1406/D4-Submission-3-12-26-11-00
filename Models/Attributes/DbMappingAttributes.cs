namespace PulseMvc.Models.Attributes;

[AttributeUsage(AttributeTargets.Class)]
public sealed class DbTableAttribute : Attribute
{
    public string Name { get; }
    public DbTableAttribute(string name) => Name = name;
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class DbKeyAttribute : Attribute
{
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class DbIgnoreAttribute : Attribute
{
}

using System.Globalization;
using Spyro.Editor.Core.Product;
namespace Spyro.Editor.Core.Updates;

/// <summary>Stable releases form a separate channel; they are never compared to beta numbers. A version belongs to one
/// product (<see cref="ProductIdentity"/>): "Spyro Editor 2.5" and "Spyro Multi-Editor 0.1" are never equal, and each
/// app parses only its own names. Spyro Editor's releases start at 1.0, the Multi-Editor beta's at 0.1.</summary>
public sealed record EditorStableReleaseVersion : IComparable<EditorStableReleaseVersion>
{
    public EditorStableReleaseVersion(int major,int minor,int patch=0,ProductIdentity? product=null)
    {Product=product??ProductIdentity.Current;if(major<Product.FirstReleaseMajor||minor<0||patch<0||major==0&&minor==0)throw new ArgumentOutOfRangeException(nameof(major));Major=major;Minor=minor;Patch=patch;}
    public int Major{get;} public int Minor{get;} public int Patch{get;}
    public ProductIdentity Product{get;}
    public string CanonicalVersion => Patch==0?$"{Major}.{Minor}":$"{Major}.{Minor}.{Patch}";
    public string DisplayName => Product.DisplayName+" "+CanonicalVersion;
    public string PackageStem => Product.PackagePrefix+"-V"+CanonicalVersion;
    public string ReleaseTag => "v"+CanonicalVersion;
    public int CompareTo(EditorStableReleaseVersion? other){if(other==null)return 1;int n=Major.CompareTo(other.Major);if(n==0)n=Minor.CompareTo(other.Minor);return n==0?Patch.CompareTo(other.Patch):n;}
    public static bool TryParse(string? value,out EditorStableReleaseVersion version,ProductIdentity? product=null)
    {version=null!;product??=ProductIdentity.Current;var parts=(value??"").Split('.');if(parts.Length is <2 or >3)return false;int[] numbers=new int[parts.Length];for(int i=0;i<parts.Length;i++)if(!int.TryParse(parts[i],NumberStyles.None,CultureInfo.InvariantCulture,out numbers[i])||numbers[i]<0||parts[i]!=numbers[i].ToString(CultureInfo.InvariantCulture))return false;if(numbers[0]<product.FirstReleaseMajor||numbers[0]==0&&numbers[1]==0||parts.Length==3&&numbers[2]==0)return false;version=new(numbers[0],numbers[1],parts.Length==3?numbers[2]:0,product);return true;}
    public static bool TryParseDisplayName(string? text,out EditorStableReleaseVersion version,ProductIdentity? product=null){version=null!;product??=ProductIdentity.Current;string prefix=product.DisplayName+" ";return text?.StartsWith(prefix,StringComparison.Ordinal)==true&&TryParse(text[prefix.Length..],out version,product);}
    public static bool TryParseReleaseTag(string? text,out EditorStableReleaseVersion version,ProductIdentity? product=null){version=null!;return text?.StartsWith("v",StringComparison.Ordinal)==true&&TryParse(text[1..],out version,product);}
}

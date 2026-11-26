using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using Unclassified.ObjectData.Attributes;

namespace Unclassified.ObjectData.UnitTests.Models;

[GenerateInitialization]
public partial class MyObjectGraph : ObjectGraph
{
	public ObjectCollection<University, int> Universities { get; }

	public ObjectCollection<Student, int> Students { get; }

	public ObjectCollection<Course, string> Courses { get; }

	/// <summary>
	/// Indicates whether the generated constructor has called <see cref="Initialize"/>.
	/// </summary>
	public bool IsInitialized { get; private set; }

	private void Initialize()
	{
		IsInitialized = true;
	}
}

[GenerateLysSerialization, GenerateJsonSerialization]
public partial class University
{
	[Key]
	public int Id { get; set; }

	public string? Name { get; set; }

	public UniField Field { get; set; }

	public UniField? SecondField { get; set; }

	public UniField[] MoreFields { get; set; } = [];

	public List<UniField?> MaybeMoreFields { get; set; } = [];

	public int? Score { get; set; }

	/// <summary>
	/// A nullable reference type property with a value that is not null initially.
	/// </summary>
	public string? Motto { get; set; } = "Initial motto";

	/// <summary>
	/// A nullable value type property with a value that is not null initially.
	/// </summary>
	public int? Rank { get; set; } = 1;

	/// <summary>
	/// A non-nullable reference type property with an initial value.
	/// </summary>
	public string Country { get; set; } = "Initial country";

	public SupportedPatterns SupportedPatterns { get; set; }

	public string[] Managers { get; set; } = [];

	public ForeignModel? ForeignModel { get; set; }

	public List<ForeignModel> ForeignModels { get; set; } = [];

	public SimpleForeignModel SimpleForeignModel { get; set; }

	[SerializeWith<AltSimpleForeignModelSerializer>]
	public List<SimpleForeignModel> SimpleForeignModels { get; set; } = [];
}

public enum UniField
{
	Technical,
	Music,
	Arts,
	OldLanguages,
	Business
}

[Flags]
public enum SupportedPatterns
{
	None = 0,
	Single = 1,
	Double = 2,
	Triple = 4
}

[GenerateLysSerialization, GenerateJsonSerialization]
public partial class Student
{
	[Key]
	public int Id { get; set; }

	public string? Name { get; set; }

	[SerializeId]
	public University? University { get; set; }

	[SerializeId]
	public Course? BestCourse { get; set; }

	// TODO: for later, needs handling in the SerializationGenerators to change the collection type as well
	//[SerializeId]
	//public University[] PreviousUniversities { get; set; } = [];

	public bool IsActive { get; set; }

	public Address? Address { get; set; }

	public List<long> ExternalIds { get; set; } = [];
}

[GenerateLysSerialization, GenerateJsonSerialization, SerializationTypeName("withBirthDate")]
public partial class StudentWithBirthDate : Student
{
	public DateOnly? BirthDate { get; set; }

	public TimeOnly? BirthTime { get; set; }

	public DateTime? DateTime { get; set; }

	public DateTimeOffset? DateTimeOffset { get; set; }
}

[GenerateLysSerialization, GenerateJsonSerialization]
public partial class Address
{
	public string? Street { get; set; }

	[SerializeIgnore]
	public string? Place { get; set; }

	public List<string> PhoneNumbers { get; set; } = [];

	public List<EmailAddress> Emails { get; set; } = [];

	// TODO: Test and implement lists of lists, also of different types (e.g. List<int[]>)

	// TODO: Inherit IResolvableObject up to each object that has a reference to such an object, even if it doesn't have a [SerializeId] property itself (also test this in the model here)
	//[SerializeId]
	//public University? University { get; set; }
}

[GenerateLysSerialization, GenerateJsonSerialization]
public abstract partial class EmailAddress
{
	public string? Email { get; set; }

	public int Priority { get; set; }
}

[GenerateLysSerialization, GenerateJsonSerialization, SerializationTypeName("withName")]
public partial class EmailAddressWithName : EmailAddress
{
	public string? Name { get; set; }
}

[GenerateLysSerialization, GenerateJsonSerialization, SerializationTypeName("withUserId")]
public partial class EmailAddressWithUserId : EmailAddress
{
	public string? UserId { get; set; }
}

[GenerateLysSerialization, GenerateJsonSerialization]
public partial class Measurement
{
	public double CO2 { get; set; }

	public string? HTTPServer { get; set; }

	public Gas Gas { get; set; }

	public Gases Gases { get; set; }
}

public enum Gas
{
	None,
	CO2,
	TVOC
}

[Flags]
public enum Gases
{
	None = 0,
	CO2 = 1,
	TVOC = 2
}

[GenerateLysSerialization, GenerateJsonSerialization]
public partial class Course
{
	[Key]
	public string CourseId { get; set; } = "";

	public string? Name { get; set; }

	public JsonObject? Content { get; set; }

	//public Dictionary<string, UniField> DictFields { get; set; } = [];
}

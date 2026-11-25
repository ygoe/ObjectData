using Unclassified.ObjectData.Generators.Util;

namespace Unclassified.ObjectData.Generators.Models;

internal record ObjectGraphModel(
	string Namespace,
	string Name,
	bool HasParameterlessConstructor,
	bool HasInitializeMethod,
	EquatableList<ObjectCollectionModel> Properties,
	EquatableList<string> Errors);

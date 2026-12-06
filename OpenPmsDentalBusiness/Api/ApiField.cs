// One field of a settings schema, as the generated field tables (Generated/ApiModels.g.cs, ApiSchemaFields) describe it. Package API-1
// (docs/specs/openpms-api-mode.md, section 3.8).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api {
	///<summary>A field of a settings schema of the pinned specification: its JSON name, its JSON type ("string", "integer", "number", "boolean",
	///"array", "object"), its format ("duration-hms", "int64", "date-time" or ""), whether null is allowed, its minimum and maximum (null when the
	///schema gives none), its default as JSON text ("" when none) and its enum values. Immutable.</summary>
	public sealed class ApiField {
		public string Name { get; }
		public string Type { get; }
		public string Format { get; }
		public bool IsNullable { get; }
		public decimal? Minimum { get; }
		public decimal? Maximum { get; }
		public string DefaultJson { get; }
		public IReadOnlyList<string> Values { get; }

		public ApiField(string name,string type,string format,bool isNullable,decimal? minimum,decimal? maximum,string defaultJson,string[] values) {
			Name=name;
			Type=type;
			Format=format;
			IsNullable=isNullable;
			Minimum=minimum;
			Maximum=maximum;
			DefaultJson=defaultJson;
			Values=Array.AsReadOnly(values);
		}

		public override string ToString() {
			return Name;
		}
	}
}

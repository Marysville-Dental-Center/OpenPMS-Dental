// API-ROWS (docs/specs/api-rows.md, section 4): the setup lists, the first area of the migration to the OpenPMS API (docs/specs/api-migration.md, section
// 5), known to the routing and switched off: its tables are routed one after another, and the area is switched on when the service serves them all.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>The setup lists area (ApiArea.SetupLists).</summary>
	public static class ApiSetupLists {
		///<summary>Where the capabilities list the area's feature, which says the API does every write of it (docs/specs/api-setup-lists-1.md, section 7).
		///</summary>
		public const string ResourcePath="/definitions";
		public const string FeatureSetupListsArea="SetupListsArea";
		///<summary>The tables whose business class has its routing. A table is added with its routing.</summary>
		public static IReadOnlyList<Type> TypesRouted { get; }=new[] { typeof(ZipCode),
			//MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, 6.2)
			typeof(Contact),typeof(StateAbbr),typeof(Letter),typeof(Site),typeof(County),typeof(DictCustom),typeof(Equipment),typeof(LanguageForeign),typeof(CertEmployee),
			typeof(Cert),typeof(AutoNoteControl),
			//MA-ROUTE-2 (docs/port-notes/MA-ROUTE-2.md): part 2
			typeof(ProcApptColor),typeof(QuestionDef),typeof(SigElementDef),typeof(SigButDef),typeof(ProcButtonQuick),typeof(ImageAdjustPreset),
			typeof(ImagingDevice),typeof(UserQuery),typeof(ApptFieldDef),
		};

		///<summary>The operations the routed tables use, from their descriptions, and those of the saves that are more than a row; the server must list them all.
		///</summary>
		public static IReadOnlyList<string> OperationIds => TypesRouted.SelectMany(x => ApiRowTables.Get(x).GetOperations()).Select(x => x.OperationId)
			.Concat(SetupLists.SetupListOperations.OperationIds).Concat(SetupLists.SetupLists2Operations.OperationIds).Distinct().ToArray();
	}
}

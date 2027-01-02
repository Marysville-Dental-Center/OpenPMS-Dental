// Combining two providers whole through the OpenPMS API (mergeProviders; docs/specs/api-procedures.md, 7.1): every table that names a provider, in one call.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	public static class ProviderMergeApi {
		///<summary>The areas whose tables name a provider: with one of them saved by the API, the program's own merge would write beside it.</summary>
		private static readonly ApiArea[] _arrayAreas=new[] { ApiArea.Procedures,ApiArea.Patients,ApiArea.Appointments,ApiArea.InsuranceSetup,ApiArea.SetupLists };
		private static readonly TimeSpan _timeout=TimeSpan.FromMinutes(10);

		public static bool IsOn() {
			return _arrayAreas.Any(x => ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(x) : ApiRouting.AreasInThisBuild.Contains(x));
		}

		///<summary>Moves everything of one provider to the other and marks the first deleted, with its log line. Throws ApiException: one refused changed nothing; one that
		///stopped part way is finished by merging the same two again.</summary>
		public static void Merge(long provNumFrom,long provNumInto) {
			(Rows.ApiRows.FuncGetSessionOverride??ApiConnection.GetSession)().Send<ApiProvider>(new ApiCall(ApiOperations.MergeProviders) { Timeout=_timeout,
				Body=new MergeProvidersRequest { ProvNumFrom=provNumFrom,ProvNumInto=provNumInto,
					ETags=Rows.ShownRecords.GetETags<OpenPmsDentalBusiness.Provider>(ApiOperations.MergeProviders,"provider",new[] { provNumFrom,provNumInto }) } });
		}
	}
}

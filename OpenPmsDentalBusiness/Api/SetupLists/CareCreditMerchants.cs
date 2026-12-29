// READS-SETUP (docs/port-notes/READS-SETUP.md): which providers have a CareCredit merchant number of their own, and whether it can be used (listCareCreditMerchants). The numbers are not in the answer:
// the service finds the number itself when it opens a page, and only Edit Provider shows them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Bridges;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	internal static class CareCreditMerchants {
		private static List<SystemCareCreditMerchant> GetAll() {
			return SetupListCalls.Send<SystemCareCreditMerchantList>(new ApiCall(ApiOperations.ListCareCreditMerchants)).Value!.Items;
		}

		///<summary>Of the provider's number for the clinic, else of the one for every clinic (ClinicNum 0).</summary>
		public static CareCreditMerchantState GetState(long provNum,long clinicNum) {
			List<SystemCareCreditMerchant> listMerchants=GetAll().FindAll(x => x.ProvNum==provNum);
			SystemCareCreditMerchant? merchant=listMerchants.Find(x => x.ClinicNum==clinicNum)??listMerchants.Find(x => x.ClinicNum==0);
			return merchant==null ? CareCreditMerchantState.None
				: SetupListCalls.ToEnum<CareCreditMerchantState>(merchant.State,ApiOperations.ListCareCreditMerchants.OperationId,nameof(SystemCareCreditMerchant.State));
		}

		///<summary>The providers with a number for this clinic; -1 for any.</summary>
		public static List<long> GetProvNums(long clinicNum) {
			return GetAll().Where(x => clinicNum<0 || x.ClinicNum==clinicNum).Select(x => x.ProvNum).Distinct().OrderBy(x => x).ToList();
		}
	}
}

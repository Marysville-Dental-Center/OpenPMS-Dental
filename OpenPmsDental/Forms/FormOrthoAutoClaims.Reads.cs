// READS-ORTHO, part 3 (docs/port-notes/READS-ORTHO.md): the list of automatic ortho claims read through the OpenPMS API: asked for in the background, in all its pages, and not drawn anew under the hands of who
// chooses in it. Off in this build, where the database answers; the rows are drawn by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace OpenPmsDental {
	public partial class FormOrthoAutoClaims {
		private ApiListWindow<DataTable>? _apiList;

		private static bool IsReadThroughApi => OrthoAutoClaimReads.IsOn();

		private void Reads_Ask() {
			_apiList??=new ApiListWindow<DataTable>(gridMain,LayoutManager,"The list of automatic ortho claims",(x,y) => OrthoAutoClaimReads.Read(y),ShowClaims,() => ShowClaims(OrthoAutoClaimReads.MakeTable()),
				x => PIn.Long(((DataRow)gridMain.ListGridRows[x].Tag)["PatPlanNum"].ToString()));
			bool isOneClinic=PrefC.HasClinicsEnabled && (Security.CurUser.ClinicIsRestricted || !comboClinics.IsAllSelected);
			_apiList.Ask(OrthoAutoClaimReads.Ask(isOneClinic ? (comboClinics.IsAllSelected ? 0 : comboClinics.ClinicNumSelected) : (long?)null));
		}

		///<summary>For the whole of the handler that makes the claims: the rows it works with stay where they are. Null when the database is read.</summary>
		private IDisposable? Reads_BeginSaves() {
			return _apiList?.Saves(isSeveral:true);
		}

		///<summary>After the claims: the list is read once more, whatever became of them.</summary>
		private void Reads_AskAgain() {
			_apiList?.Forget();
			Reads_Ask();
		}

		///<summary>What earlier tries left of the rows chosen, by PatPlanNum. False, having said why, when it cannot be read. dictEarlier is null when the database is read, which is asked for each row.</summary>
		private bool TryGetEarlier(IEnumerable<DataRow> rows,out Dictionary<long,OrthoAutoEarlier>? dictEarlier) {
			dictEarlier=null;
			if(!IsReadThroughApi) {
				return true;
			}
			Dictionary<long,DateTime> dictDatesDue=rows.ToDictionary(x => PIn.Long(x["PatPlanNum"].ToString()),x => PIn.Date(x["OrthoAutoNextClaimDate"].ToString()));
			Dictionary<long,OrthoAutoEarlier>? dictRead=null;
			bool isRead=ApiListWindow.TryRead(this,() => dictRead=OrthoAutoClaimReads.GetEarlier(dictDatesDue));
			dictEarlier=dictRead;
			return isRead && dictRead!=null;
		}
	}
}

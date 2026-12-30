// READS-EHR, part 2 (docs/port-notes/READS-EHR.md): the list of a patient's lab orders read through the OpenPMS API: asked for in the background, in all its pages. Off in this build, where the database answers; the rows are
// drawn by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormEhrLabOrders {
		private ApiListWindow<List<EhrLabShown>>? _apiList;

		///<summary>For the window's opening, and after an order was added, imported or changed: the list is read in any case.</summary>
		private void FillGrid() {
			if(!EhrLabReads.IsOn()) {
				ShowOrders(EhrLabs.GetAllForPat(PatCur.PatNum).Select(x => new EhrLabShown(x,x.ListEhrLabResults.Count)).ToList());
				return;
			}
			_apiList??=new ApiListWindow<List<EhrLabShown>>(gridMain,LayoutManager,"Lab Orders",(x,y) => EhrLabReads.ReadOrders(y),ShowOrders,() => ShowOrders(new List<EhrLabShown>()),
				x => ((EhrLab)gridMain.ListGridRows[x].Tag).EhrLabNum);
			_apiList.Forget();
			_apiList.Ask(EhrLabReads.AskOrders(PatCur.PatNum));
		}

		///<summary>Around what changes orders: the rows stay where they are meanwhile. Null when the database is read.</summary>
		private IDisposable? Reads_BeginSaves() {
			return _apiList?.Saves(isSeveral:true);
		}
	}
}

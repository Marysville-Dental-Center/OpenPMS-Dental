// Change User of a signature box while the procedures area, treatment plans, the orthodontic chart or sheets are saved through the OpenPMS API (docs/specs/api-procedures.md, 7.1, "Signatures"): the other person
// signs in there too, for the window's boxes only, and is signed out when the window closes, however it closes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.TreatPlansArea;

namespace OpenPmsDental {
	public static class SignerL {
		///<summary>The other people who sign in this window; none until Change User. They are signed out once it is closed, and at the latest when it is disposed, which also
		///an exception does.</summary>
		public static ApiSigners Open(Form form) {
			ApiSigners apiSigners=new ApiSigners();
			form.FormClosed+=(sender,e) => apiSigners.Dispose();
			form.Disposed+=(sender,e) => apiSigners.Dispose();
			return apiSigners;
		}

		///<summary>The user whom Change User let sign in signs in this box from now on. With apiArea off nothing is sent, and the caller writes its own log entry. False when
		///the API does not take them, after showing why: the box then keeps who it had. place: where, when the change is logged after a domain sign-in.</summary>
		public static bool TryChange(Form form,ApiSigners apiSigners,int box,Userod userodFrom,Userod userodTo,bool isDomainAuthenticated,ApiSignerPlace? place=null,
			long patNum=0,long procNum=0,ApiArea apiArea=ApiArea.Procedures)
		{
			if(!(apiArea==ApiArea.TreatmentPlans ? TreatPlanCalls.IsOn() : apiArea==ApiArea.Clinical ? ClinicalCalls.IsOn() : apiArea==ApiArea.Images ? ImagesCalls.IsOn()
				: ProceduresArea.IsOn())) {
				return true;
			}
			form.Cursor=Cursors.WaitCursor;
			try {
				ApiRouting.IsRouted(apiArea);//throws when the API cannot be used
				apiSigners.Change(box,userodTo.UserNum,isDomainAuthenticated,place,patNum,procNum,userodFrom.UserNum);
				return true;
			}
			catch(ApiException ex) {
				ProceduresQuestionL.ShowRefusal(form,ex);
				return false;
			}
			finally {
				form.Cursor=Cursors.Default;
			}
		}
	}
}

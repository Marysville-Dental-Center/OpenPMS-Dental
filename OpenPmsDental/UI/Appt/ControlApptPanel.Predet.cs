// PREDET-2 (docs/specs/predetermination-decision.md, section 2): the appointment's PreAuth tag and bubble line read the provider's decisions: a
// declined procedure no longer needs a preauthorization, a ticked one is "PreAuth on its way". The states come from the OpenPMS API, read on a worker
// thread the first time a tagged appointment of the patient is drawn and kept for a short while (PredetStatesCache); until they are read, and
// without an API address, the tag is Open Dental's. ControlApptPanel.PreAuth.cs calls GetPreAuthTag instead of reading the flag column. Section 7
// (F4): with the decisions read, a procedure only the practice's list names is tagged too, as the Predet column marks it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Task=System.Threading.Tasks.Task;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental.UI {
	public partial class ControlApptPanel {
		private PredetStatesCache? _predetStatesCache;

		///<summary>The tag and the codes for the appointment: Open Dental's (the flag and codes columns) unless the patient's states say otherwise.
		///</summary>
		private (string Tag,string Codes) GetPreAuthTag(DataRow? dataRow) {
			string flag=GetPreAuthValue(dataRow!,Appointments.PreAuthFlagColumn);
			string codes=GetPreAuthValue(dataRow!,Appointments.PreAuthCodesColumn);
			if(ApiConnection.GetAddress()==null) {
				return (flag,codes);
			}
			//F4 (design section 7): the procedures column lists every candidate, the practice's list included, so an appointment with no flag can
			//still need one once the decisions are read.
			List<(long ProcNum,string ProcCode)> listProcs=PredetLogic.ParsePreAuthProcs(GetPreAuthValue(dataRow!,Appointments.PreAuthProcsColumn));
			long patNum=PIn.Long(GetPreAuthValue(dataRow!,"PatNum"),false);
			if(listProcs.Count==0 || patNum<=0) {
				return (flag,codes);
			}
			if(_predetStatesCache==null) {
				_predetStatesCache=new PredetStatesCache(TimeProvider.System);
			}
			PredetRead? predetRead=_predetStatesCache.Get(patNum);
			if(predetRead==null) {
				if(!_isPrinting && IsHandleCreated && SynchronizationContext.Current!=null && _predetStatesCache.StartRead(patNum)) {
					_=PredetReadAsync(patNum);
				}
				return (flag,codes);
			}
			if(!predetRead.IsShown) {
				return (flag,codes);
			}
			(string Tag,string Codes) tag=PredetLogic.GetApptTag(listProcs,predetRead.Find,flag!="" ? flag : Appointments.GetPreAuthFlagText());
			if(tag.Tag==PredetLogic.TAG_ON_ITS_WAY) {
				tag.Tag=Lan.g(this,PredetLogic.TAG_ON_ITS_WAY);
			}
			return tag;
		}

		///<summary>True when the tag is the "on its way" one (drawn in the secondary text colour, not as a need).</summary>
		private bool IsPreAuthTagOnItsWay(string tag) {
			return tag!="" && tag==Lan.g(this,PredetLogic.TAG_ON_ITS_WAY);
		}

		private async Task PredetReadAsync(long patNum) {
			PredetRead? predetRead=null;
			try {
				predetRead=await PredetL.ReadAsync(patNum);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("PREDET: the appointment tag's predeterminations could not be read: "+ex.GetType().Name);
			}
			if(IsDisposed || _predetStatesCache==null) {
				return;
			}
			_predetStatesCache.Set(patNum,predetRead);
			if(predetRead!=null && predetRead.IsShown) {
				_isValidMain=false;
				RedrawAsNeeded();
			}
		}
	}
}

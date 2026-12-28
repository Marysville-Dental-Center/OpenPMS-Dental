// SREL-1 (docs/specs/scheduling-releases.md, section 4): the Planned Appointment Tracker's Released filter on a computer with an OpenPMS API address.
// Ticked, the list keeps the planned appointments with an open release (options all taken first, then waiting, then open), and the Notes column gives
// the release instead. The releases are read from the API on Refresh; scheduling a row works as before, and the API closes the release.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Scheduling;

namespace OpenPmsDental {
	public partial class FormTrackNext {
		private UI.CheckBox? _checkReleased;
		///<summary>The open release of each listed planned appointment, by AptNum, while Released is ticked; null otherwise.</summary>
		private Dictionary<long,SchedulingRelease>? _dictReleases;

		///<summary>At Load: the Released box under Refresh, with an API address.</summary>
		private void SchedulingReleases_MakeFilter() {
			if(!UserControlSchedulingRelease.IsShown()) {
				return;
			}
			SchedulingReleases_AddFilter();
		}

		///<summary>Adds the box (also the gallery's call).</summary>
		private void SchedulingReleases_AddFilter() {
			_checkReleased=new UI.CheckBox();
			_checkReleased.Name="checkReleased";
			_checkReleased.Text=Lan.g(this,"Released");
			_checkReleased.Bounds=new Rectangle(butRefresh.Left,butRefresh.Bottom+LayoutManager.Scale(7),butRefresh.Width,LayoutManager.Scale(18));
			_checkReleased.Anchor=butRefresh.Anchor;
			_checkReleased.Font=butRefresh.Font;//the window's scaled font, as its other controls have it
			_checkReleased.Click+=(sender,e) => {
				RefreshAptList();
				FillGrid();
			};
			LayoutManager.Add(_checkReleased,this);
		}

		private bool SchedulingReleases_IsFiltered() {
			return _checkReleased!=null && _checkReleased.Checked;
		}

		///<summary>After the planned appointments are read: with Released ticked, keeps those with an open release, in the tracker's order. A refusal
		///is shown and leaves the list empty.</summary>
		private void SchedulingReleases_Filter() {
			_dictReleases=null;
			if(!SchedulingReleases_IsFiltered()) {
				return;
			}
			long clinicNum=PrefC.HasClinicsEnabled ? Math.Max(0,comboClinic.ClinicNumSelected) : 0;
			List<SchedulingRelease> listReleases=new List<SchedulingRelease>();
			string error="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the released appointments from the OpenPMS API...");
			progressWin.ActionMain=() => {
				try {
					SchedulingReleaseApiClient client=new SchedulingReleaseApiClient(ApiConnection.GetSession);
					foreach(string state in SchedulingReleaseLogic.ListOpenStates) {
						listReleases.AddRange(client.ListInState(state,clinicNum));
					}
				}
				catch(Exception ex) when(ex is ApiException || ex is ApiConfigurationException || ex is SchedulingReleaseNotServedException) {
					ApiLog.Write("SREL-1: the tracker's releases could not be read: "+ex.GetType().Name);
					error=ex.Message;
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled || error!="") {
				if(error!="") {
					MessageBox.Show(this,Lan.g(this,error));
				}
				_listAppointmentsPlanned=new List<Appointment>();
				_dictReleases=new Dictionary<long,SchedulingRelease>();
				return;
			}
			_dictReleases=SchedulingReleaseLogic.GetShownByPlannedApt(listReleases);
			Dictionary<long,SchedulingRelease> dictReleases=_dictReleases;
			_listAppointmentsPlanned=_listAppointmentsPlanned.Where(x => dictReleases.ContainsKey(x.AptNum))
				.OrderBy(x => SchedulingReleaseLogic.GetTrackerRank(dictReleases[x.AptNum])).ToList();//stable: the chosen order within each rank
		}

		///<summary>READS-APPT: the same for a list from the OpenPMS API, whose answer has the releases.</summary>
		private List<Appointment> SchedulingReleases_Take(List<AppointmentWorklistItem> listItems) {
			_dictReleases=null;
			if(SchedulingReleases_IsFiltered()) {
				_dictReleases=listItems.Where(x => x.Release!=null).ToDictionary(x => x.Appointment.AptNum,x => x.Release!);
				listItems=listItems.Where(x => x.Release!=null).OrderBy(x => SchedulingReleaseLogic.GetTrackerRank(x.Release!)).ToList();//stable: the chosen order within each rank
			}
			return listItems.Select(x => x.Appointment).ToList();
		}

		///<summary>The Notes column's heading and text: the release's, while Released is ticked.</summary>
		private string SchedulingReleases_GetHeading() {
			return _dictReleases==null ? Lan.g(this,"Notes") : Lan.g(this,"Release");
		}

		private string SchedulingReleases_GetText(Appointment appointment) {
			if(_dictReleases==null) {
				return appointment.Note;
			}
			return _dictReleases.TryGetValue(appointment.AptNum,out SchedulingRelease? schedulingRelease)
				? Lan.g(this,SchedulingReleaseLogic.GetTrackerText(schedulingRelease,aptNum => Appointments.GetOneApt(aptNum)?.AptDateTime)) : "";
		}
	}
}

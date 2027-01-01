// READS-EDITPAT (docs/port-notes/READS-EDITPAT.md; docs/specs/api-reads.md, section 15): Edit Patient read through the OpenPMS API, in one question, while the window stands and says that it is loading.
// It does not follow what changes: the save says when somebody else changed the same. With the area off, the database is read before the window shows. The fields are filled by the same code
// either way (FillWindow).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	public partial class FormPatientEdit {
		///<summary>What the window was filled from. Null while the answer is on its way.</summary>
		private PatientEditParts? _patientEditParts;
		private ScreenLoader<PatientEditParts>? _screenLoader;
		private ScreenLoader<PatientReferralsParts>? _screenLoaderReferrals;
		private ScreenLoader<string>? _screenLoaderChartNumber;
		private bool _isWatchWanted;

		///<summary>Filled from an answer of the API, whose save asks what the window asked of the database before.</summary>
		private bool IsReadThroughApi => _patientEditParts?.Stored!=null;

		#region The window
		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!PatientEditReads.IsOn()) {
				return false;
			}
			ScreenNoticePanel screenNoticePanel=new ScreenNoticePanel(LayoutManager,_ => PanelClient.ClientRectangle);
			LayoutManager.Add(screenNoticePanel,PanelClient);
			PanelClient.Resize+=(sender,e) => screenNoticePanel.Place();
			//The window is new and has nothing that could stay: it is empty until the answer is there, and says so only when that takes longer.
			ScreenLoadNotice screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => BeginInvoke(x),(screenLoadNoticeKind,text) => screenNoticePanel.SetNotice(
				screenLoadNoticeKind==ScreenLoadNoticeKind.Waiting ? ScreenLoadNoticeKind.Loading : screenLoadNoticeKind,text),Lan.g(this,"Loading..."));
			FormClosed+=(sender,e) => screenLoadNotice.Dispose();
			PanelClient.Enabled=false;//no key goes to a field that is not filled yet
			_screenLoader=TaskSideWindows.CreateLoader<PatientEditParts>(this,x => screenLoadNotice.Tell(x));
			long patNum=Patient.PatNum;
			_screenLoader.Start(x => PatientEditReads.ReadAsync(patNum,x),Reads_Show,Reads_Fail);
			return true;
		}

		private void Reads_Show(PatientEditParts patientEditParts) {
			void fill() {
				PanelClient.Enabled=true;
				FillWindow(patientEditParts);
				if(_isWatchWanted) {
					WatchUnsavedEdits();
				}
			}
			if(IsNew) {//its Cancel deletes the patient: it is never closed by itself, and stays as it is
				fill();
			}
			else {
				OpeningWindow.Fill(this,fill,() => PanelClient.Enabled=false);
			}
		}

		private void Reads_Fail(Exception exception) {
			if(IsDisposed || DialogResult!=DialogResult.None) {
				return;
			}
			TaskSideWindows.TellNoAnswer(this,exception,"Selected patient has been deleted by another workstation.");
			DialogResult=DialogResult.Cancel;
			Close();
		}
		#endregion The window

		#region Referrals
		///<summary>After a window that can have changed them. actionShown: once they are shown.</summary>
		private void RefreshReferrals(Action? actionShown=null) {
			if(!IsReadThroughApi) {
				_listRefAttaches=RefAttaches.Refresh(Patient.PatNum);
				FillReferrals();
				actionShown?.Invoke();
				return;
			}
			long patNum=Patient.PatNum;
			_screenLoaderReferrals??=TaskSideWindows.CreateLoader<PatientReferralsParts>(this);
			_screenLoaderReferrals.Start(x => ReferralReads.ReadOfPatientAsync(patNum,isBackground:true,x),patientReferralsParts => {
				_listRefAttaches=patientReferralsParts.ListRefAttaches;
				FillReferrals();
				actionShown?.Invoke();
			},x => TaskSideWindows.TellNoAnswer(this,x));
		}
		#endregion Referrals

		#region The county
		///<summary>Those whose name begins as typed, by name. Read through the API they are in memory, so typing asks nothing.</summary>
		private County[] GetCountiesLike(string name) {
			return IsReadThroughApi ? Counties.GetWhere(x => x.CountyName.StartsWith(name,StringComparison.CurrentCultureIgnoreCase)).ToArray() : Counties.Refresh(name).ToArray();
		}
		#endregion The county

		#region The chart number
		///<summary>Auto. One that was typed while the answer was on its way stays.</summary>
		private void AskForChartNumber() {
			string typed=textChartNumber.Text;
			_screenLoaderChartNumber??=TaskSideWindows.CreateLoader<string>(this);
			_screenLoaderChartNumber.Start(PatientEditReads.ReadNextChartNumberAsync,chartNumber => {
				if(textChartNumber.Text==typed) {
					ShowChartNumber(chartNumber);
				}
			},x => {
				if(x is ApiException apiException && apiException.Code==PatientEditRouted.CodeChartNumberTooLarge) {
					SetupListsL.ShowRefusal(apiException);
					return;
				}
				TaskSideWindows.TellNoAnswer(this,x);
			});
		}

		private void ShowChartNumber(string chartNumber) {
			textChartNumber.Text=chartNumber;
			_errorProvider.SetError(textChartNumber,"");
		}
		#endregion The chart number

		#region What the user may not see
		///<summary>There is a birth date, and it is not on this computer.</summary>
		private bool IsBirthdateNotTold => OpenPmsDentalBusiness.Api.Rows.ApiLeftOut.IsNotKnown(_patientOld,nameof(OpenPmsDentalBusiness.Patient.Birthdate));

		///<summary>For the conditions of required fields.</summary>
		private int GetAgeForConditions() {
			if(_isBirthdayMasked && IsBirthdateNotTold) {
				return _patientOld.AgeTold??0;
			}
			DateTime dateBirth=_isBirthdayMasked ? _patientOld.Birthdate : odDatePickerBirthDate.GetDateTime();
			int age=DateTime.Today.Year-dateBirth.Year;
			if(dateBirth>DateTime.Today.AddYears(-age)) {
				age--;
			}
			return age;
		}

		///<summary>What was shown on request is from then on what the window opened with: only another value is a change.</summary>
		private void KeepShownSsn(string ssn) {
			if(!PatientCalls.IsSsnMask(_patientOld.SsnShown)) {
				return;
			}
			PatientEditReads.TellSsn(_patientOld,ssn);
			PatientEditReads.TellSsn(Patient,ssn);
		}

		private void KeepShownBirthdate(DateTime birthdate) {
			if(!IsBirthdateNotTold) {
				return;
			}
			PatientEditReads.TellBirthdate(_patientOld,birthdate);
			PatientEditReads.TellBirthdate(Patient,birthdate);
		}
		#endregion What the user may not see
	}
}

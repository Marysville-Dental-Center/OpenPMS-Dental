// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): Edit Claim Procedure read through the OpenPMS API. With the area off, the database is read. Two questions go out together when it opens: what it shows
// beside its row, and the row's estimate as it is now, which the program always worked out again there. After that only the estimate is asked for, when something typed changes it. What is typed stays.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using InsBlueBookLog=OpenPmsDentalBusiness.InsBlueBookLog;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using Patient=OpenPmsDentalBusiness.Patient;
using ClaimProcEditData=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimProcEditData;

namespace OpenPmsDental {
	public partial class FormClaimProc {
		///<summary>Null: read from the database.</summary>
		private ApiScreen<ClaimProcEditQuestion,ClaimProcEditData>? _apiScreenClaimProc;
		private ScreenLoadNotice? _screenLoadNoticeReads;
		private ScreenNoticePanel? _screenNoticePanelReads;
		private readonly List<Control> _listControlsWaiting=new List<Control>();
		private bool _isFilled;
		private bool _isSaidGone;
		///<summary>Of the newest answer.</summary>
		private ClaimProcEditData? _claimProcEditData;
		///<summary>The number of the newest estimate that was asked for; an older one's answer is dropped.</summary>
		private int _numEstimate;
		private bool _isEstimateWaiting;
		///<summary>It came before what the window shows; taken when the window is filled.</summary>
		private OpenPmsDentalBusiness.Api.ClaimProc? _claimProcEstimateEarly;

		private bool IsReadThroughApi => _apiScreenClaimProc!=null;

		#region What is asked
		///<summary>False: not read this way. Else the rest of Initialize is done when the answer is there.</summary>
		private bool Reads_Open() {
			if(!ClaimReads.IsOn()) {
				return false;
			}
			foreach(Control control in PanelClient.Controls.Cast<Control>().Where(x => x.Enabled)) {
				_listControlsWaiting.Add(control);
			}
			_listControlsWaiting.ForEach(x => x.Enabled=false);
			_screenNoticePanelReads=new ScreenNoticePanel(LayoutManager,_ => PanelClient.ClientRectangle) { Bounds=PanelClient.ClientRectangle,Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
			LayoutManager.Add(_screenNoticePanelReads,PanelClient);
			_screenLoadNoticeReads=new ScreenLoadNotice(TimeProvider.System,Reads_Invoke,(kind,text) => _screenNoticePanelReads.SetNotice(kind,text),
				Lan.g(this,"Loading..."));
			ClaimProcEditQuestion claimProcEditQuestion=new ClaimProcEditQuestion(_claimProc);
			_apiScreenClaimProc=new ApiScreen<ClaimProcEditQuestion,ClaimProcEditData>(new ApiScreenSurroundings { ActionInvoke=Reads_Invoke },"Edit Claim Procedure",
				(x,y) => new ClaimProcEditData(x,y),Reads_Draw,Reads_StateChanged);
			FormClosed+=(sender,e) => Reads_End();
			Disposed+=(sender,e) => Reads_End();//a window that was never closed would ask again, for nobody
			_apiScreenClaimProc.Ask(claimProcEditQuestion);
			_apiScreenClaimProc.WhenShown(Reads_Fill);
			if(IsEstimated()) {
				Estimate_Ask();
			}
			return true;
		}

		private void Reads_End() {
			_numEstimate++;//nobody waits for it any more
			_apiScreenClaimProc!.Dispose();
			_screenLoadNoticeReads!.Dispose();
		}

		private void Reads_Invoke(Action action) {
			BeginInvoke(action);
		}
		#endregion What is asked

		#region What came
		private void Reads_Draw(ClaimProcEditData claimProcEditData) {
			if(IsDisposed) {
				return;
			}
			_claimProcEditData=claimProcEditData;
			if(_isFilled && _claimProc.ProcNum!=0) {//nobody types there; the first answer is filled in after the drawing: messages may come with it
				FillAllowed();
				FillFeeScheds();
			}
		}

		private void Reads_Fill() {
			if(IsDisposed || _isFilled || _claimProcEditData==null) {
				return;
			}
			OpeningWindow.Fill(this,() => {
				_isFilled=true;
				_listControlsWaiting.ForEach(x => x.Enabled=true);
				SelectNextControl(null,forward:true,tabStopOnly:true,nested:true,wrap:true);//none has the cursor since they were disabled
				InitializeRow();
				if(DialogResult==DialogResult.None && _claimProcEstimateEarly!=null) {
					Estimate_Show(_claimProcEstimateEarly);
				}
				_listControlsWaiting.Clear();
			},() => {
				_isFilled=false;
				_listControlsWaiting.ForEach(x => x.Enabled=false);
			});
			_claimProcEstimateEarly=null;
		}

		private void Reads_StateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			if(IsDisposed || _isFilled) {
				return;//what is shown stays, and it is asked for again by itself
			}
			if(screenLoadState==ScreenLoadState.Failed && exception is ApiException apiExceptionGone && apiExceptionGone.Status==404) {
				Reads_Invoke(Reads_SayGone);
				return;
			}
			string text="";
			if(screenLoadState==ScreenLoadState.Failed) {
				text=Lan.g(this,"The claim procedure cannot be shown now.")+"\r\n"+ApiException.GetNoticeText(exception)+"\r\n\r\n"
					+Lan.g(this,"Open PMS keeps trying. The claim procedure shows here as soon as there is an answer.");
			}
			_screenLoadNoticeReads!.Tell(screenLoadState,text);
		}

		private void Reads_SayGone() {
			if(IsDisposed || _isSaidGone) {
				return;
			}
			_isSaidGone=true;//first: the window may be closed while the message is open
			MsgBox.Show(this,"This claim procedure has been deleted by another user.");
			DialogResult=DialogResult.Cancel;
		}
		#endregion What came

		#region The estimate
		///<summary>As ComputeAmounts asks ComputeBaseEst: not for a row by total, nor for a lab (Canada), whose estimate follows from its procedure.</summary>
		private bool IsEstimated() {
			return _claimProc.ProcNum!=0 && (_procedure==null || _procedure.ProcNumLab==0) && !_claimProc.IsTransfer && !_claimProc.IsOverpay
				&& (!_claimProc.NoBillIns || _claimProc.Status==ClaimProcStatus.CapEstimate || _claimProc.Status==ClaimProcStatus.CapComplete);
		}

		private ApiCall Estimate_MakeCall() {
			return ClaimProcEstimate.MakeCall(_claimProc,_procedure,isHistory:IsOpenedFromProcEdit);
		}

		///<summary>In the background: whoever types does not wait. The newest one counts.</summary>
		private async void Estimate_Ask() {
			int num=++_numEstimate;
			_isEstimateWaiting=true;
			try {
				ApiCall apiCall=Estimate_MakeCall();
				OpenPmsDentalBusiness.Api.ClaimProc claimProcAnswer=await System.Threading.Tasks.Task.Run(() => ClaimProcEstimate.Read(apiCall));
				if(num!=_numEstimate || IsDisposed) {
					return;
				}
				_isEstimateWaiting=false;
				if(_isFilled) {
					Estimate_Show(claimProcAnswer);
				}
				else {
					_claimProcEstimateEarly=claimProcAnswer;
				}
			}
			catch(ApiException ex) {
				//Still waiting for it: Save asks once more, and says why when it fails again
				ApiLog.Write("READS-RD6: the estimate of claim procedure "+_claimProc.ClaimProcNum+" not worked out: "+ex.ToLogLine());
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				FriendlyException.Show(Lan.g(this,"The estimate could not be shown."),ex);
			}
		}

		private void Estimate_Show(OpenPmsDentalBusiness.Api.ClaimProc claimProcAnswer) {
			if(!IsEstimated()) {
				return;
			}
			double dedApplied=_claimProc.DedApplied;
			double writeOff=_claimProc.WriteOff;
			ClaimProcEstimate.Apply(claimProcAnswer,_claimProc);
			if(groupClaimInfo.Visible) {//there the typed ones count, as ShowAmounts took them when this was asked for
				_claimProc.DedApplied=dedApplied;
				_claimProc.WriteOff=writeOff;
			}
			ShowAmounts(isTyped:false);
			if(_numEstimate==1) {//nothing was changed here yet: the row as Edit Claim compares it afterwards
				ClaimProcInitial=_claimProc.Copy();
			}
		}

		///<summary>Before Save: the estimate of what is typed is there. False: it could not be worked out, which was said, and nothing is saved.</summary>
		private bool Estimate_Finish() {
			if(!IsReadThroughApi || !_isEstimateWaiting || !IsEstimated()) {
				return true;
			}
			bool isOfOpening=_numEstimate==1;
			_numEstimate++;
			try {
				ClaimProcEstimate.Apply(ClaimProcEstimate.Read(Estimate_MakeCall()),_claimProc);
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-RD6: the estimate of claim procedure "+_claimProc.ClaimProcNum+" not worked out for the save: "+ex.ToLogLine());
				MessageBox.Show(this,Lan.g(this,"The estimate could not be worked out, so nothing was saved. Please try again.")+"\r\n"+ex.Message);
				return false;
			}
			_isEstimateWaiting=false;
			ShowAmounts();
			if(isOfOpening) {
				ClaimProcInitial=_claimProc.Copy();
			}
			return true;
		}
		#endregion The estimate

		#region What the window asks of them
		private Claim? GetClaimOfRow() {
			return IsReadThroughApi ? _claimProcEditData!.Claim : Claims.GetClaim(_claimProc.ClaimNum);
		}

		///<summary>This one among them.</summary>
		private List<ClaimProc> GetClaimProcsOfClaim() {
			return IsReadThroughApi ? _claimProcEditData!.ListOtherClaimProcsOfClaim.Append(_claimProc.Copy()).OrderBy(x => x.ClaimProcNum).ToList()
				: ClaimProcs.RefreshForClaims(new List<long> { _claimProc.ClaimNum }).ToList();
		}

		private string GetPlanText() {
			if(!IsReadThroughApi) {
				return InsPlans.GetDescript(_claimProc.PlanNum,_family,_listInsPlans,_claimProc.InsSubNum,InsSubs.RefreshForFam(_family));
			}
			return InsPlans.GetDescript(_claimProc.PlanNum,_family,_listInsPlans,_claimProc.InsSubNum,_listInsSub,x => _claimProcEditData!.ListPeople.FirstOrDefault(y => y.PatNum==x)??new Patient(),
				AreInsPlansOfClaim ? InsPlans.IsOfFamily(_claimProc.PlanNum,_family,_listInsSub,_listPatPlans) : (bool?)null);
		}

		///<summary>The schedules that the procedure's fees are from, and the code that the plan pays in its place.</summary>
		private void FillFeeScheds() {
			ClaimProcEditDataFees claimProcEditDataFees=_claimProcEditData!.Fees!;
			InsPlan insPlan=InsPlans.GetPlan(_claimProc.PlanNum,_listInsPlans);
			textFeeSched.Text=FeeScheds.GetDescription(claimProcEditDataFees.FeeSched??0);
			textSubstCode.Text=claimProcEditDataFees.SubstCodeNum==null ? "" : ProcedureCodes.GetStringProcCode(claimProcEditDataFees.SubstCodeNum.Value);
			textPPOFeeSched.Text=insPlan.PlanType=="p" ? FeeScheds.GetDescription(claimProcEditDataFees.PpoFeeSched??0) : "---";
			textAllowedFeeSched.Text=claimProcEditDataFees.AllowedFeeSched==null ? "---" : FeeScheds.GetDescription(claimProcEditDataFees.AllowedFeeSched.Value);
		}

		///<summary>Whether the blue book estimates the row's allowed fee: by the plans alone.</summary>
		private bool IsBlueBookUsed() {
			return IsReadThroughApi ? BlueBookEstimateData.IsUsedFor(_claimProc,_listInsPlans,_listInsSub,_listPatPlans) : BlueBookEstimateData_.IsValidForEstimate(_claimProc,false);
		}

		private List<InsBlueBookLog> GetBlueBookLogs(out InsBlueBookLog? insBlueBookLogNext) {
			if(!IsReadThroughApi) {
				insBlueBookLogNext=BlueBookEstimateData_.CreateInsBlueBookLog(_claimProc,false);
				return InsBlueBookLogs.GetAllByClaimProcNum(_claimProc.ClaimProcNum);
			}
			insBlueBookLogNext=_claimProcEditData!.BlueBookText==null ? null
				: new InsBlueBookLog { ClaimProcNum=_claimProc.ClaimProcNum,AllowedFee=_claimProc.InsEstTotal,Description=_claimProcEditData.BlueBookText };
			return _claimProcEditData.ListInsBlueBookLogs.ToList();
		}

		private List<PayPlan> GetPayPlans() {
			return IsReadThroughApi ? _claimProcEditData!.ListPayPlans.ToList()
				: PayPlans.GetValidInsPayPlans(_claimProc.PatNum,_claimProc.PlanNum,_claimProc.InsSubNum,_claimProc.ClaimNum);
		}
		#endregion What the window asks of them
	}
}

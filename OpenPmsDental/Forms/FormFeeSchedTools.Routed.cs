// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, S17): the Fee Tools window's tools through the OpenPMS API, which runs them by itself: the window starts a run,
// shows how far it is and can stop it between two fees. The window's checks and questions are the ones it always had; the audit trail is the API's.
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
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	public partial class FormFeeSchedTools {
		///<summary>A run stops between two fees, so its end comes soon after a cancel; the window waits this long for it, to say what was written.</summary>
		private const int CANCEL_WAIT_MS=15000;

		///<summary>What to read or write: the fee schedule with the group chosen, or the clinic and provider.</summary>
		private FeeToolRunStart MakeStart(string kind,long feeSchedNum,long clinicNum,long provNum) {
			FeeToolRunStart feeToolRunStart=new FeeToolRunStart { Kind=kind,FeeSched=feeSchedNum,ProvNum=provNum };
			if(checkShowGroups.Checked && comboGroup.SelectedIndex>-1) {
				feeToolRunStart.FeeSchedGroupNum=comboGroup.GetSelected<FeeSchedGroup>().FeeSchedGroupNum;
			}
			else {
				feeToolRunStart.ClinicNum=clinicNum;
			}
			return feeToolRunStart;
		}

		///<summary>Starts the tool and shows its progress until it has ended. Null when it was cancelled, which says nothing more, as the tools never did, and when it was refused
		///or did not end well, which was shown.</summary>
		private FeeToolRun? RunTool(FeeToolRunStart feeToolRunStart,string progressText,Dictionary<string,string>? answers=null,Func<ApiQuestion,string?>? funcAsk=null) {
			FeeToolRun? feeToolRun=null;
			if(!InsuranceL.TrySave(() => feeToolRun=FeeTools.Start(feeToolRunStart,answers,funcAsk??(x => InsuranceL.Ask(x) ? InsuranceCalls.Yes : null)))) {
				return null;
			}
			ProgressWin progressWin=new ProgressWin();
			progressWin.ActionMain=() => feeToolRun=FeeTools.Follow(feeToolRun!,x => {
				int percent=FeeTools.GetPercent(x);
				ODEvent.Fire(ODEventType.ProgressBar,new ProgressBarHelper(progressText,percent+"%",blockValue:percent,progressStyle:ProgBarStyle.Blocks));
			},() => progressWin.CancellationToken.IsCancellationRequested);
			progressWin.StartingMessage=progressText;
			progressWin.IsBlocks=true;
			progressWin.WorkerStopWaitMS=CANCEL_WAIT_MS;
			if(!InsuranceL.TrySave(progressWin.ShowDialog)) {//The run goes on without the program.
				return null;
			}
			if(progressWin.IsCancelled || feeToolRun!.State==InsuranceRuns.Cancelled) {
				return null;
			}
			string textStopped=FeeTools.GetStoppedText(feeToolRun);
			if(textStopped=="") {
				return feeToolRun;
			}
			MessageBox.Show(this,textStopped);
			return null;
		}

		///<summary>Clears the fees chosen and says when it is done.</summary>
		private void ClearRouted(long feeSchedNum,long clinicNum,long provNum) {
			Cursor=Cursors.WaitCursor;
			bool isCleared=InsuranceL.TrySave(() => FeeTools.Run(MakeStart(FeeTools.Clear,feeSchedNum,clinicNum,provNum)));
			Cursor=Cursors.Default;
			if(isCleared) {
				MsgBox.Show(this,"Done");
			}
		}

		private bool CopyRouted(FeeSched feeSched,long fromClinicNum,long fromProvNum,FeeSched feeSchedTo,List<long> listClinicNumsTo,long toProvNum,DateTime dateEffective) {
			FeeToolRunStart feeToolRunStart=MakeStart(FeeTools.Copy,feeSched.FeeSchedNum,fromClinicNum,fromProvNum);
			feeToolRunStart.ToFeeSched=feeSchedTo.FeeSchedNum;
			feeToolRunStart.ToProvNum=toProvNum;
			feeToolRunStart.DateEffective=InsuranceCalls.ToDay(dateEffective);
			if(feeToolRunStart.FeeSchedGroupNum!=null) {
				feeToolRunStart.ToFeeSchedGroupNum=comboGroupTo.GetSelected<FeeSchedGroup>().FeeSchedGroupNum;
			}
			else {
				feeToolRunStart.ToClinicNums=listClinicNumsTo;
			}
			return RunTool(feeToolRunStart,Lan.g(this,"Copying fees")+"...")!=null;
		}

		private bool IncreaseRouted(long feeSchedNum,long clinicNum,long provNum,DateTime dateAsOf,DateTime dateEffectiveNew,int percent,int round) {
			FeeToolRunStart feeToolRunStart=MakeStart(FeeTools.Increase,feeSchedNum,clinicNum,provNum);
			feeToolRunStart.AsOf=InsuranceCalls.ToDay(dateAsOf);
			feeToolRunStart.DateEffective=InsuranceCalls.ToDay(dateEffectiveNew);
			feeToolRunStart.Percent=percent;
			feeToolRunStart.RoundTo=round;
			//The window has said how many fees there are of the clinic's or provider's own.
			return RunTool(feeToolRunStart,Lan.g(this,"Modifying fees, please wait..."),new Dictionary<string,string> { [FeeTools.CodeOnlyOverrides]=InsuranceCalls.Yes })!=null;
		}

		private bool ImportRouted(string[] arrayLines,long feeSchedNum,long clinicNum,long provNum,DateTime dateEffective) {
			FeeToolRunStart feeToolRunStart=MakeStart(FeeTools.Import,feeSchedNum,clinicNum,provNum);
			feeToolRunStart.DateEffective=InsuranceCalls.ToDay(dateEffective);
			List<FeeToolRunStartLinesItem> listLines=FeeTools.ToLines(arrayLines,dateEffective);
			for(int i=0;i<listLines.Count;i+=FeeTools.LinesMax) {
				feeToolRunStart.Lines=listLines.Skip(i).Take(FeeTools.LinesMax).ToList();
				if(RunTool(feeToolRunStart,"Importing fees...")==null) {
					return false;
				}
			}
			return true;
		}

		private FeeCodeCopyResult? CopyCodeRouted(long codeNumFrom,long codeNumTo,long feeSchedNum) {
			FeeToolRun? feeToolRun=RunTool(new FeeToolRunStart { Kind=FeeTools.CopyCode,CodeNum=codeNumFrom,ToCodeNum=codeNumTo,FeeSched=feeSchedNum==0 ? (long?)null : feeSchedNum },
				Lan.g(this,"Copying fees")+"...");
			return feeToolRun==null ? null : new FeeCodeCopyResult { CountFeeScheds=feeToolRun.FeeScheds,CountInserted=feeToolRun.Inserted,CountUpdated=feeToolRun.Updated,
				CountDeleted=feeToolRun.Deleted,CountUnchanged=feeToolRun.Unchanged };
		}
	}
}

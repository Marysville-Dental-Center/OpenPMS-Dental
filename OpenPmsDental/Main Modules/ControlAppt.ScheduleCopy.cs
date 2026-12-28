// The schedule copy (docs/specs/schedule-copy.md, section 4): the button under the text that says that the schedule has no answer. It is there only when this computer has a copy for the user who is signed in.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class ControlAppt {
		private UI.Button? _butScheduleCopy;
		private FormScheduleCopy? _formScheduleCopy;
		///<summary>Why the days have no answer.</summary>
		private Exception? _exceptionPeriod;
		private string _textScheduleCopyOver="";
		///<summary>Counts the notices, so that a file that was read for an earlier one shows nothing.</summary>
		private int _countScheduleCopyOffers;

		///<summary>With each notice of the schedule. textNotice: what stands over the button.</summary>
		private async void ScheduleCopyOffer(ScreenLoadNoticeKind screenLoadNoticeKind,string textNotice) {
			int countOffers=++_countScheduleCopyOffers;
			if(_butScheduleCopy!=null) {
				_butScheduleCopy.Visible=false;
			}
			long userNum=Security.CurUser?.UserNum??0;
			if(screenLoadNoticeKind!=ScreenLoadNoticeKind.Failed || userNum==0 || !ScheduleCopies.IsHelpFor(_exceptionPeriod)) {
				return;
			}
			try {
				ScheduleCopy? scheduleCopy=await Task.Run(() => ScheduleCopies.GetForUser(userNum));
				if(scheduleCopy!=null && countOffers==_countScheduleCopyOffers && !IsDisposed) {
					ScheduleCopyButtonShow(scheduleCopy,textNotice);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Schedule copy: not offered: "+ex.GetType().Name);
			}
		}

		private void ScheduleCopyButtonShow(ScheduleCopy scheduleCopy,string textNotice) {
			if(_butScheduleCopy==null) {
				_butScheduleCopy=new UI.Button { Name="butScheduleCopy",Visible=false,Size=new Size(LayoutManager.Scale(240),LayoutManager.Scale(26)) };
				_butScheduleCopy.Click+=butScheduleCopy_Click;
				LayoutManager.Add(_butScheduleCopy,contrApptPanel.Parent!);
				contrApptPanel.SizeChanged+=(sender,e) => ScheduleCopyButtonPlace();
			}
			_textScheduleCopyOver=textNotice;
			_butScheduleCopy.Text=ScheduleCopyTexts.GetButton(scheduleCopy.CopiedAt,AppointmentPeriodReads.GetNow());
			ScheduleCopyButtonPlace();
			_butScheduleCopy.BringToFront();
			_butScheduleCopy.Visible=true;
		}

		private void ScheduleCopyButtonPlace() {
			Size size=new Size(LayoutManager.Scale(240),LayoutManager.Scale(26));
			int y=ScreenNoticePanel.GetTextBottom(contrApptPanel.Size,_textScheduleCopyOver,LayoutManager)+LayoutManager.Scale(12);
			LayoutManager.Move(_butScheduleCopy!,new Rectangle(contrApptPanel.Left+Math.Max(0,(contrApptPanel.Width-size.Width)/2),contrApptPanel.Top+y,size.Width,size.Height));
		}

		private async void butScheduleCopy_Click(object? sender,EventArgs e) {
			try {
				if(_formScheduleCopy!=null && !_formScheduleCopy.IsDisposed) {
					_formScheduleCopy.Activate();
					return;
				}
				long userNum=Security.CurUser?.UserNum??0;
				ScheduleCopy? scheduleCopy=await Task.Run(() => ScheduleCopies.GetForUser(userNum));//as it is now
				if(IsDisposed || userNum!=(Security.CurUser?.UserNum??0)) {
					return;
				}
				if(scheduleCopy==null) {//its days ended meanwhile
					_butScheduleCopy!.Visible=false;
					return;
				}
				if(_formScheduleCopy!=null && !_formScheduleCopy.IsDisposed) {
					return;//a second click
				}
				_formScheduleCopy=FormScheduleCopy.Make(scheduleCopy,() => _appointmentPeriodScreen?.State==ScreenLoadState.Shown,isScheduleBehind:true);
				_formScheduleCopy.Show();//beside the program, which can be worked in
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Schedule copy: not shown: "+ex.GetType().Name);
				MsgBox.Show(this,"The copy of the schedule could not be shown.");
			}
		}
	}
}

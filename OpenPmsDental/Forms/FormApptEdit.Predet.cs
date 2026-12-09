// PREDET-3 (docs/specs/predetermination-decision.md, section 5): the appointment window says what it knows of the predeterminations of the
// procedures on the appointment, from the OpenPMS API's states (read in the background, never waited for): when the answer is expected (booked
// before then, once: "the patient's portion is an estimate until then"), the payer's figures once answered, and a warning when the payer's estimate
// lapses before the visit. A note, not a block; shown only with an API address. FormApptEdit.cs only gains the call marked PREDET-3.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Task=System.Threading.Tasks.Task;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	public partial class FormApptEdit {
		///<summary>The note: a panel that draws the warning lines in the danger colour and the others in the text colour, wrapped, a line that does
		///not fit ending with an ellipsis.</summary>
		private Panel? _panelPredet;
		private PredetApptNote? _predetApptNote;

		///<summary>At the end of Load: reads the states of the treatment-planned procedures on the appointment in the background, then shows the note.</summary>
		private void Predet_Load() {
			if(_appointment==null || _patient==null || _listProceduresForAppointment==null || ApiConnection.GetAddress()==null) {
				return;
			}
			List<(long ProcNum,string ProcCode)> listProcs=Predet_GetProcs();
			if(listProcs.Count==0) {
				return;
			}
			_=Predet_LoadAsync(_patient.PatNum,listProcs);
		}

		///<summary>The procedures on this appointment (or planned appointment) that are treatment planned, with their codes.</summary>
		private List<(long ProcNum,string ProcCode)> Predet_GetProcs() {
			return _listProceduresForAppointment
				.Where(x => x.ProcStatus.In(ProcStat.TP,ProcStat.TPi) && (_isPlanned ? x.PlannedAptNum==_appointment.AptNum : x.AptNum==_appointment.AptNum))
				.Select(x => (x.ProcNum,ProcedureCodes.GetStringProcCode(x.CodeNum)))
				.ToList();
		}

		private async Task Predet_LoadAsync(long patNum,List<(long ProcNum,string ProcCode)> listProcs) {
			try {
				PredetRead? predetRead=await PredetL.ReadAsync(patNum);
				if(IsDisposed || predetRead==null || !predetRead.IsShown) {
					return;//Not read: the window says nothing (the Treatment Plan module says why).
				}
				DateTime? dateAppt=_isPlanned || _appointment.AptStatus.In(ApptStatus.UnschedList,ApptStatus.Planned) ? (DateTime?)null : _appointment.AptDateTime;
				Predet_ShowNote(PredetApptNotes.GetNote(dateAppt,listProcs.Select(x => (x.ProcCode,predetRead.Find(x.ProcNum))),CultureInfo.CurrentCulture));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("PREDET: the appointment window's predeterminations could not be read: "+ex.GetType().Name);
			}
		}

		///<summary>Shows the note between the requirements and the appointment note, over the empty foot of the middle column. Also called by the
		///gallery (no Load).</summary>
		private void Predet_ShowNote(PredetApptNote predetApptNote) {
			if(predetApptNote.IsEmpty) {
				return;
			}
			_predetApptNote=predetApptNote;
			if(_panelPredet==null) {
				int left=labelApptNote.Left;
				int top=panel1.Top+textRequirement.Bottom+LayoutManager.Scale(4);
				_panelPredet=new Panel();
				_panelPredet.Name="panelPredet";
				_panelPredet.Bounds=new Rectangle(left,top,textNote.Right-left,Math.Max(LayoutManager.Scale(17),labelApptNote.Top-top));
				_panelPredet.Anchor=labelApptNote.Anchor;
				_panelPredet.Paint+=Predet_PanelPaint;
				_panelPredet.Resize+=(sender,e) => _panelPredet.Invalidate();
				LayoutManager.Add(_panelPredet,this);
				_panelPredet.BringToFront();
			}
			_panelPredet.AccessibleName=predetApptNote.Text;
			_panelPredet.Invalidate();
		}

		///<summary>Draws the note's lines top down in the appointment note label's font (scaled with the window): the warnings in the danger colour,
		///the rest in the text colour; each wraps, and the last that fits ends with an ellipsis.</summary>
		private void Predet_PanelPaint(object? sender,PaintEventArgs e) {
			if(_panelPredet==null || _predetApptNote==null) {
				return;
			}
			Font font=labelApptNote.Font;
			int width=_panelPredet.ClientSize.Width;
			int height=_panelPredet.ClientSize.Height;
			int y=0;
			const TextFormatFlags flags=TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl;
			for(int i=0;i<_predetApptNote.ListLines.Count && y<height;i++) {
				string line=_predetApptNote.ListLines[i];
				int heightLine=TextRenderer.MeasureText(e.Graphics,line,font,new Size(width,int.MaxValue),flags).Height;
				Color color=i<_predetApptNote.CountWarningLines ? UiTheme.Danger : UiTheme.Text;
				TextRenderer.DrawText(e.Graphics,line,font,new Rectangle(0,y,width,Math.Min(heightLine,height-y)),color,flags);
				y+=heightLine;
			}
		}
	}
}

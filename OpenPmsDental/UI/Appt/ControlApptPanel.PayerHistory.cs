// PAYER-FREQ (docs/specs/payer-history-frequencies.md, section 1.6): an appointment the payer's limits affect gets a "$" or "?" mark in its upper
// right corner, beside the view's corner marks (InsToSend[!], VerifyIns[V]), boxed and sized as they are, in the theme's warning colour; its
// bubble gets one line; a double-click on a "$" opens the Treatment Plan module on the patient (a "?" opens Edit Appointment, as a double-click
// on the appointment does). ControlAppt reads the view's checks (PayerHistoryMarks) and gives them with SetPayerHistoryView; ControlApptPanel.cs
// calls DrawPayerHistoryMark after the upper right elements, DrawBubblePayerHistory after the bubble's fields and TryPayerHistoryMarkDoubleClick
// first in OnDoubleClick.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental.UI {
	///<summary>A double-click on an appointment's "$" mark: the patient whose Treatment Plan module opens.</summary>
	public class PayerHistoryMarkEventArgs:EventArgs {
		public long PatNum { get; set; }
		public long AptNum { get; set; }
	}

	public partial class ControlApptPanel {
		private PayerHistoryView _payerHistoryView=PayerHistoryView.Empty;
		private bool _isPayerHistoryShown;
		///<summary>Each appointment's mark as last drawn, in the appointment's own coordinates, with the mark.</summary>
		private readonly Dictionary<long,(RectangleF Rectangle,string Mark)> _dictPayerHistoryMarks=new Dictionary<long,(RectangleF,string)>();

		///<summary>A double-click on a "$" mark (Treatment Plan module on the patient).</summary>
		public event EventHandler<PayerHistoryMarkEventArgs>? PayerHistoryMarkDoubleClicked;

		///<summary>On the UI thread: the view's checks and whether marks show (the API lists the operation, the user has its permissions).</summary>
		public void SetPayerHistoryView(PayerHistoryView payerHistoryView,bool isShown) {
			_payerHistoryView=payerHistoryView;
			_isPayerHistoryShown=isShown;
			_dictPayerHistoryMarks.Clear();
			_isValidMain=false;
			_bubbleApptIdx=-1;//the bubble is drawn again with its line
			RedrawAsNeeded();
		}

		private string GetPayerHistoryMark(DataRow? dataRow) {
			if(!_isPayerHistoryShown || dataRow==null || !dataRow.Table.Columns.Contains("AptNum")) {
				return "";
			}
			return PayerHistoryMarks.GetMark(_payerHistoryView.Get(PIn.Long(dataRow["AptNum"].ToString(),false)));
		}

		///<summary>After the upper right elements, at the point the next one would draw: the mark as a boxed letter in the warning colour. Returns the
		///point after it, as DrawElement does.</summary>
		private PointF DrawPayerHistoryMark(Graphics g,PointF pointDraw,DataRow dataRoww,float widthAppt,float heightAppt) {
			string mark=GetPayerHistoryMark(dataRoww);
			if(mark=="" || widthAppt<WidthProvOnAppt+5) {
				return pointDraw;
			}
			bool isVertical=ApptViewCur==null || ApptViewCur.StackBehavUR==ApptViewStackBehavior.Vertical;
			float widthText=Math.Max(5,g.MeasureString(mark,_font).Width);
			if(isVertical && pointDraw.Y+_heightLine+1>heightAppt) {
				return pointDraw;
			}
			if(pointDraw.X-widthText<=WidthProvOnAppt) {
				return pointDraw;
			}
			PointF pointUpperLeft=new PointF(pointDraw.X-(int)widthText,pointDraw.Y);
			RectangleF rectangleLayout=new RectangleF(pointUpperLeft,new SizeF(widthText,_heightLine+1));
			rectangleLayout.Y+=2;
			RectangleF rectangleBack=new RectangleF(pointUpperLeft.X,pointUpperLeft.Y+1,widthText,_heightLine);
			Color colorText=UiTheme.Warning;
			if(_isPrinting && PrintColorBehavior==ApptPrintColorBehavior.Grayscale) {
				colorText=DesaturateColor(colorText);
			}
			using SolidBrush brushText=new SolidBrush(colorText);
			using StringFormat stringFormat=new StringFormat { Alignment=StringAlignment.Near };
			g.FillRectangle(_brushWhite,rectangleBack);
			g.DrawString(mark,_font,brushText,rectangleLayout,stringFormat);
			g.DrawRectangle(_penBlack,rectangleBack.X,rectangleBack.Y,rectangleBack.Width,rectangleBack.Height);
			_dictPayerHistoryMarks[PIn.Long(dataRoww["AptNum"].ToString(),false)]=(rectangleBack,mark);
			if(isVertical) {
				return new PointF(pointDraw.X,pointDraw.Y+_heightLine);
			}
			return new PointF(pointDraw.X-(int)widthText-3,pointDraw.Y);
		}

		///<summary>The bubble's payer history line (red, as the bubble's other warnings), or nothing. Returns the new y.</summary>
		private float DrawBubblePayerHistory(Graphics g,Font font,DataRow dataRow,float x,float y,int widthBubble) {
			if(GetPayerHistoryMark(dataRow)=="") {
				return y;
			}
			WorkflowFrequencyCheck? workflowFrequencyCheck=_payerHistoryView.Get(PIn.Long(dataRow["AptNum"].ToString(),false));
			string text=PayerHistoryMarks.GetBubbleLine(workflowFrequencyCheck,CultureInfo.CurrentCulture,s => Lan.g("ControlApptPanel",s));
			if(text=="") {
				return y;
			}
			float height=g.MeasureString(text,font,widthBubble-(int)x).Height;
			using SolidBrush brushText=new SolidBrush(UiTheme.Warning);
			g.DrawString(text,font,brushText,new RectangleF(x,y,widthBubble-(int)x,height));
			return y+height;
		}

		///<summary>First in OnDoubleClick: true when the double-click was on a "$" mark (the event was raised). A "?" mark goes on to Edit Appointment,
		///as any double-click on the appointment.</summary>
		private bool TryPayerHistoryMarkDoubleClick() {
			if(!_isPayerHistoryShown || _listApptLayoutInfos==null || TableAppointments==null) {
				return false;
			}
			int idxAppt=HitTestAppt(_pointMouseOrigin);
			if(idxAppt<0 || idxAppt>=TableAppointments.Rows.Count || idxAppt>=_listApptLayoutInfos.Count) {
				return false;
			}
			DataRow dataRow=TableAppointments.Rows[idxAppt];
			long aptNum=PIn.Long(dataRow["AptNum"].ToString(),false);
			if(!_dictPayerHistoryMarks.TryGetValue(aptNum,out (RectangleF Rectangle,string Mark) mark)) {
				return false;
			}
			PointF pointMain=TranslateContrToMain(_pointMouseOrigin);
			RectangleF rectangleBounds=_listApptLayoutInfos[idxAppt].RectangleBounds;
			PointF pointLocal=new PointF(pointMain.X-rectangleBounds.X,pointMain.Y-rectangleBounds.Y);
			RectangleF rectangleHit=mark.Rectangle;
			rectangleHit.Inflate(1,1);
			if(!rectangleHit.Contains(pointLocal) || PayerHistoryMarks.GetOpen(mark.Mark)!=PayerHistoryMarkOpen.TreatPlan) {
				return false;
			}
			PayerHistoryMarkDoubleClicked?.Invoke(this,new PayerHistoryMarkEventArgs { PatNum=PIn.Long(dataRow["PatNum"].ToString(),false),AptNum=aptNum });
			return true;
		}
	}
}

// READS-S2 (docs/port-notes/READS-S2.md, "Operatories not shown"): an operatory of the view that belongs to a clinic the user may not see. Its column says "Not shown to you" instead of looking empty, and takes no
// appointment and no blockout.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.UI {
	public partial class ControlApptPanel {
		private HashSet<long> _hashSetOpNumsNotShown=new HashSet<long>();

		///<summary>The operatories that the answer with these days left out for this user.</summary>
		public void SetOpsNotShown(IEnumerable<long> opNums) {
			_hashSetOpNumsNotShown=opNums.ToHashSet();
			_isValidMain=false;
			RedrawAsNeeded();//as for the tables
		}

		public bool IsOpShown(long opNum) {
			return !_hashSetOpNumsNotShown.Contains(opNum);
		}

		///<summary>The operatories of ListOpsVisible that take an appointment.</summary>
		public List<Operatory> GetListOpsBookable() {
			return ListOpsVisible.FindAll(x => IsOpShown(x.OperatoryNum));
		}

		///<summary>Before something is put into an operatory. False with the reason on the screen when it is one that is not shown.</summary>
		public bool IsOpAllowed(long opNum) {
			if(IsOpShown(opNum)) {
				return true;
			}
			MsgBox.Show(this,"What is in this operatory is not shown to you. Nothing can be put into it.");
			return false;
		}

		///<summary>The columns that are not shown, in main bitmap coordinates; in a week one for each day.</summary>
		private IEnumerable<RectangleF> GetColumnsNotShown() {
			for(int i=0;i<ListOpsVisible.Count;i++) {
				if(IsOpShown(ListOpsVisible[i].OperatoryNum)) {
					continue;
				}
				if(!IsWeeklyView) {
					yield return new RectangleF(i*_widthOpCol,0,_widthOpCol,_heightMain);
					continue;
				}
				for(int d=0;d<ListDayOfWeeks.Count;d++) {
					yield return new RectangleF(d*_widthWeekDay+i*_widthWeekAppt,0,_widthWeekAppt,_heightMain);
				}
			}
		}

		///<summary>Over the background, the hours and the blockouts, and under the appointments: one of the user's own clinic can be in such an operatory.</summary>
		private void DrawOpsNotShown(Graphics g) {
			if(_hashSetOpNumsNotShown.Count==0) {
				return;
			}
			using SolidBrush brush=new SolidBrush(_isPrinting ? Color.White : UiTheme.GetColor(EnumUiColor.SurfaceSubtle));
			using Pen pen=new Pen(UiTheme.GetColor(EnumUiColor.Stroke));
			foreach(RectangleF rectangle in GetColumnsNotShown()) {
				g.FillRectangle(brush,rectangle);
				g.DrawLine(pen,rectangle.Left,rectangle.Top,rectangle.Left,rectangle.Bottom);
				g.DrawLine(pen,rectangle.Right,rectangle.Top,rectangle.Right,rectangle.Bottom);
				if(_isPrinting) {
					RectangleF rectanglePage=RectangleF.Intersect(rectangle,g.VisibleClipBounds);
					DrawTextNotShown(g,rectanglePage,_fontOpsHeaders,new List<RectangleF>());
				}
			}
		}

		///<summary>On the screen the text stands in the middle of the part of the column that can be seen, wherever it is scrolled to.</summary>
		private void DrawTextsNotShown(Graphics g) {
			if(_hashSetOpNumsNotShown.Count==0) {
				return;
			}
			List<RectangleF> listAppts=(_listApptLayoutInfos??new List<ApptLayoutInfo>()).Select(x => ToContr(x.RectangleBounds)).ToList();
			foreach(RectangleF rectangle in GetColumnsNotShown()) {
				RectangleF rectangleContr=ToContr(rectangle);
				RectangleF rectangleSeen=RectangleF.FromLTRB(rectangleContr.Left,_heightProvOpHeaders,rectangleContr.Right,_heightProvOpHeaders+_heightMainVisible);
				DrawTextNotShown(g,rectangleSeen,_fontOpsHeaders,listAppts.FindAll(x => x.Width>0 && x.IntersectsWith(rectangleSeen)));
			}
		}

		///<summary>Once in the column, beside the appointments that are in it, never over them; upright where the column is narrower than a word.</summary>
		private void DrawTextNotShown(Graphics g,RectangleF rectangle,Font font,List<RectangleF> listAppts) {
			string text=Lan.g(this,"Not shown to you");
			using StringFormat stringFormat=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center };
			float pad=LayoutManager.ScaleF(2);
			float widthWord=text.Split(' ').Max(x => g.MeasureString(x,font).Width);
			bool isUpright=widthWord>rectangle.Width-2*pad;
			if(isUpright) {
				stringFormat.FormatFlags=StringFormatFlags.DirectionVertical;
			}
			SizeF size=isUpright ? g.MeasureString(text,font,new SizeF(rectangle.Width,rectangle.Height),stringFormat) : g.MeasureString(text,font,new SizeF(rectangle.Width-2*pad,rectangle.Height),stringFormat);
			float top=GetTopNotShown(rectangle.Top,rectangle.Bottom,size.Height+2*pad,listAppts);
			if(size.Width<1 || float.IsNaN(top)) {
				return;
			}
			using SolidBrush brush=new SolidBrush(_isPrinting ? Color.Black : UiTheme.GetColor(EnumUiColor.TextSecondary));
			g.DrawString(text,font,brush,new RectangleF(rectangle.Left,top,rectangle.Width,size.Height+2*pad),stringFormat);
		}

		///<summary>Where a text of this height stands: in the middle, or as near to it as the appointments leave room; NaN for nowhere.</summary>
		public static float GetTopNotShown(float topColumn,float bottomColumn,float height,List<RectangleF> listAppts) {
			float topMiddle=(topColumn+bottomColumn-height)/2;
			return listAppts.SelectMany(x => new[] { x.Top-height,x.Bottom }).Prepend(topMiddle)
				.Where(x => x>=topColumn && x+height<=bottomColumn && !listAppts.Exists(y => y.Top<x+height && y.Bottom>x))
				.OrderBy(x => Math.Abs(x-topMiddle)).DefaultIfEmpty(float.NaN).First();
		}
	}
}

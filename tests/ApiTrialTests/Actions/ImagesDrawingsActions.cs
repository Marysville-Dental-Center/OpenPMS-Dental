// The Images area: what staff draw on an image or a mount with the mouse: lines, pen, polygons, texts and the scale (docs/specs/api-images-forms.md, section 6; port note MA-ROUTE-IMAGES).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using static ApiTrialTests.Actions.ImagesModule;
using static ApiTrialTests.Actions.ImagesWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ImagesDrawingsActions {
		private const EnumPermType EDIT=EnumPermType.ImageEdit;

		public static readonly TrialAction[] Actions=new[] {
			#region New
			new TrialAction("A line is drawn on a picture",ArrangePicture,x => Draw(x,EnumDrawMode.Line,display =>
				Drag(display,new PointF(40,40),new PointF(70,60),new PointF(90,80)))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A line is drawn with two clicks",ArrangePicture,x => Draw(x,EnumDrawMode.Line,display => {
				Mouse(display,"MouseDown",40,40);
				Mouse(display,"MouseUp",40,40);
				Mouse(display,"MouseMove",90,80);
				Mouse(display,"MouseDown",90,80);
				Mouse(display,"MouseUp",90,80);
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A curve is drawn on a picture with the pen",ArrangePicture,x => Draw(x,EnumDrawMode.Pen,display =>
				Drag(display,new PointF(40,40),new PointF(50,45),new PointF(60,60),new PointF(75,62)))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A shape is drawn on a mount",ArrangeMount,x => DrawOnMount(x,EnumDrawMode.Polygon,display =>
				Drag(display,new PointF(40,60),new PointF(80,60),new PointF(80,100),new PointF(40,100)))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A line is drawn on a mount",ArrangeMount,x => DrawOnMount(x,EnumDrawMode.Line,display =>
				Drag(display,new PointF(40,60),new PointF(80,90)))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A text is written on a picture",ArrangePicture,x => {
				InText(x,frm => {
					Type(frm,"textDrawText","Watch this one");
					Press(frm,"butSave_Click");
				});
				Draw(x,EnumDrawMode.Text,display => Mouse(display,"MouseDown",120,60));
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A text is written on a mount",ArrangeMount,x => {
				InText(x,frm => {
					Type(frm,"textDrawText","Before the filling");
					Press(frm,"butSave_Click");
				});
				DrawOnMount(x,EnumDrawMode.Text,display => Mouse(display,"MouseDown",60,180));
			}) { Permission=EDIT,DaysAgo=1 },
			#endregion New

			#region Changed
			new TrialAction("A line gets one more point at its end",ArrangeLine,x => Draw(x,EnumDrawMode.Line,display =>
				Drag(display,new PointF(150,120),new PointF(170,140),new PointF(180,150)))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The end of a line is moved",ArrangeLine,x => Draw(x,EnumDrawMode.LineEditPoints,display =>
				Drag(display,new PointF(100,100),new PointF(95,120),new PointF(90,130)))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A line is bent in its middle",ArrangeLine,x => Draw(x,EnumDrawMode.LineEditPoints,display =>
				Drag(display,new PointF(125,110),new PointF(125,125),new PointF(125,140)))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A line gets another colour",ArrangeLine,x => Draw(x,EnumDrawMode.ChangeColor,display => {
				Mouse(display,"MouseDown",123,109);
				Mouse(display,"MouseUp",123,109);
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A text is dragged to another place",ArrangeText,x => Draw(x,EnumDrawMode.Text,display =>
				Drag(display,new PointF(65,65),new PointF(85,90),new PointF(105,125)))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A text is changed in its window",ArrangeText,x => {
				InText(x,frm => {
					Type(frm,"textDrawText","Filled");
					Type(frm,"textFontSize","14");
					Press(frm,"butSave_Click");
				});
				ShowText(x,GetDrawing(x,"text"));
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A text with a semicolon is dragged",x => {
				ArrangePicture(x);
				ImageDraw imageDraw=new ImageDraw { DocNum=x.Keys["document"],ColorDraw=Color.Red,ColorBack=Color.White,DrawType=ImageDrawType.Text,FontSize=12 };
				imageDraw.SetLocAndText(new Point(60,60),"Upper; left; watch");
				x.Keys["text"]=ImageDraws.Insert(imageDraw);
			},x => Draw(x,EnumDrawMode.Text,display => Drag(display,new PointF(65,65),new PointF(85,90),new PointF(105,125)))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A point of a line with two is taken away with Shift",ArrangeLine,x => {
				Draw(x,EnumDrawMode.LineEditPoints,display => ClickWithShift(display,150,120));
				SayCount(x);
			}) { Permission=EDIT,DaysAgo=1 },
			#endregion Changed

			#region The scale
			new TrialAction("The scale of a picture is set",ArrangePicture,x => {
				InScale(x,"mm","50");
				Draw(x,EnumDrawMode.LineSetScale,display => { });
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The scale of a picture is changed",ArrangeScale,x => {
				InScale(x,"cm","20");
				Draw(x,EnumDrawMode.LineSetScale,display => { });
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The scale of a mount is set",ArrangeMount,x => {
				InScale(x,"mm","40");
				DrawOnMount(x,EnumDrawMode.LineSetScale,display => { });
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The measure of a line is written beside it",ArrangeScale,x => {
				InText(x,frm => Press(frm,"butSave_Click"));
				Draw(x,EnumDrawMode.LineMeasure,display => {
					Mouse(display,"MouseMove",125,110);
					Mouse(display,"MouseDown",125,110);
				});
			}) { Permission=EDIT,DaysAgo=1 },
			#endregion The scale

			#region Away
			new TrialAction("A line is erased",ArrangeLine,x => Draw(x,EnumDrawMode.Eraser,display => {
				Mouse(display,"MouseDown",120,105);
				Mouse(display,"MouseUp",120,105);
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The eraser leaves the findings of the analysis",ArrangeFinding,x => WithAnalysisOn(() => {
				Draw(x,EnumDrawMode.Eraser,display => {
					Mouse(display,"MouseDown",40,30);
					Mouse(display,"MouseUp",40,30);
				});
				SayCount(x);
			})) { Permission=EDIT,DaysAgo=1,ChangesNothing="the eraser takes only what staff drew" },
			new TrialAction("A text is deleted in its window",ArrangeText,x => {
				InText(x,frm => Press(frm,"butDelete_Click"));
				ShowText(x,GetDrawing(x,"text"));
			}) { Permission=EDIT,DaysAgo=1 },
			#endregion Away

			#region The analysis's findings
			new TrialAction("A finding of the analysis gets another colour",ArrangeFinding,x => WithAnalysisOn(() => Draw(x,EnumDrawMode.ChangeColor,display => {
				Mouse(display,"MouseDown",40,30);
				Mouse(display,"MouseUp",40,30);
			}))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The end of a finding is moved",ArrangeFinding,x => WithAnalysisOn(() => Draw(x,EnumDrawMode.LineEditPoints,display =>
				Drag(display,new PointF(60,40),new PointF(70,50),new PointF(80,60))))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A finding is bent in its middle",ArrangeFinding,x => WithAnalysisOn(() => Draw(x,EnumDrawMode.LineEditPoints,display =>
				Drag(display,new PointF(40,30),new PointF(40,45),new PointF(40,60))))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A finding of two points is clicked with Shift",ArrangeFinding,x => WithAnalysisOn(() => {
				Draw(x,EnumDrawMode.LineEditPoints,display => ClickWithShift(display,60,40));
				SayCount(x);
			})) { Permission=EDIT,DaysAgo=1,ChangesNothing="a finding is not deleted by hand" },
			new TrialAction("The text of a finding is dragged to another place",ArrangeFindingText,x => WithAnalysisOn(() => Draw(x,EnumDrawMode.Text,display =>
				Drag(display,new PointF(65,65),new PointF(85,90),new PointF(105,125))))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The text of a finding gets another place in its window",ArrangeFindingText,x => WithAnalysisOn(() => {
				InText(x,frm => {
					Type(frm,"textLocX","90");
					Type(frm,"textLocY","30");
					Press(frm,"butSave_Click");
				});
				ShowText(x,GetDrawing(x,"text"));
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The text of a finding can be neither typed over nor deleted in its window",ArrangeFindingText,x => WithAnalysisOn(() => {
				InText(x,frm => {
					object textBox=Get<object>(frm,"textDrawText");
					x.Say("Only to read",textBox.GetType().GetProperty("ReadOnly")!.GetValue(textBox)!);
					Press(frm,"butDelete_Click");
				});
				ShowText(x,GetDrawing(x,"text"));
				SayCount(x);
			})) { Permission=EDIT,DaysAgo=1,ChangesNothing="Delete is off for a finding" },
			new TrialAction("Hidden findings are left alone",x => {
				ArrangeFinding(x);
				x.Keys["text"]=AddFindingText(x.Keys["document"]);
			},x => WithAnalysisOn(() => {
				InDocument(x,display => {
					ShowDrawings(display,showFindings:false);
					UseOnFindings(display);
				});
				SayCount(x);
			})) { Permission=EDIT,DaysAgo=1,ChangesNothing="no tool finds what is not on the screen" },
			new TrialAction("A line is drawn from the end of one that is hidden",ArrangeLine,x => {
				InDocument(x,display => {
					ShowDrawings(display,showOwn:false);
					DrawWith(display,EnumDrawMode.Line,y => Drag(y,new PointF(150,120),new PointF(170,140),new PointF(180,150)));
				});
				SayCount(x);
			}) { Permission=EDIT,DaysAgo=1 },
			#endregion The analysis's findings

			#region Somebody else meanwhile
			new TrialAction("A text is changed that somebody else erased meanwhile",ArrangeText,x => {
				InText(x,frm => {
					Type(frm,"textDrawText","Filled");
					Press(frm,"butSave_Click");
				});
				ShowText(x,(ImageDraw)x.Kept["text"]);
				SayCount(x);
			}) { Permission=EDIT,DaysAgo=1,Read=x => x.Kept["text"]=GetDrawing(x,"text"),Between=x => ImageDraws.Delete(x.Keys["text"]),ChangesNothing="the text is not there any more" },
			new TrialAction("A text is changed that somebody else moved meanwhile",ArrangeText,x => {
				InText(x,frm => {
					Type(frm,"textDrawText","Filled");
					Press(frm,"butSave_Click");
				});
				ShowText(x,(ImageDraw)x.Kept["text"]);
				SayCount(x);
			}) { Permission=EDIT,DaysAgo=1,Read=x => x.Kept["text"]=GetDrawing(x,"text"),Between=x => {
				ImageDraw imageDraw=GetDrawing(x,"text");
				imageDraw.SetLoc(new Point(10,10));
				ImageDraws.Update(imageDraw);
			} },
			#endregion Somebody else meanwhile
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two people draw on one picture",ArrangePicture,
				x => Draw(x,EnumDrawMode.Line,display => Drag(display,new PointF(40,40),new PointF(70,60),new PointF(90,80))),
				x => Draw(x,EnumDrawMode.Pen,display => Drag(display,new PointF(200,40),new PointF(210,60),new PointF(230,80))),
				x => x.Say("Drawings",string.Join(", ",GetDrawings(x).Select(y => y.DrawType.ToString()).OrderBy(y => y,StringComparer.Ordinal)))) { Permission=EnumPermType.ImagingModule },
			new TrialRace("Two people draw on one mount",ArrangeMount,
				x => DrawOnMount(x,EnumDrawMode.Line,display => Drag(display,new PointF(40,60),new PointF(80,90))),
				x => DrawOnMount(x,EnumDrawMode.Polygon,display => Drag(display,new PointF(220,60),new PointF(250,60),new PointF(250,100))),
				x => x.Say("Drawings",string.Join(", ",ImageDraws.RefreshForMount(x.Keys["mount"]).Select(y => y.DrawType.ToString()).OrderBy(y => y,StringComparer.Ordinal)))) { Permission=EnumPermType.ImagingModule },
		};

		#region How they begin
		private static void ArrangeLine(TrialContext trialContext) {
			ArrangePicture(trialContext);
			trialContext.Keys["line"]=AddLine(trialContext.Keys["document"]);
		}

		///<summary>A line, and a scale to measure it by.</summary>
		private static void ArrangeScale(TrialContext trialContext) {
			ArrangeLine(trialContext);
			ImageDraw imageDraw=new ImageDraw { DocNum=trialContext.Keys["document"],DrawType=ImageDrawType.ScaleValue };
			imageDraw.SetScale(50,1,"mm");
			ImageDraws.Insert(imageDraw);
		}

		private static void ArrangeFinding(TrialContext trialContext) {
			ArrangePicture(trialContext);
			trialContext.Keys["finding"]=AddFinding(trialContext.Keys["document"]);
		}

		private static void ArrangeFindingText(TrialContext trialContext) {
			ArrangePicture(trialContext);
			trialContext.Keys["text"]=AddFindingText(trialContext.Keys["document"]);
		}

		private static void ArrangeText(TrialContext trialContext) {
			ArrangePicture(trialContext);
			ImageDraw imageDraw=new ImageDraw { DocNum=trialContext.Keys["document"],ColorDraw=Color.Red,ColorBack=Color.White,DrawType=ImageDrawType.Text,FontSize=12 };
			imageDraw.SetLocAndText(new Point(60,60),"Watch this one");
			trialContext.Keys["text"]=ImageDraws.Insert(imageDraw);
		}
		#endregion How they begin

		#region What staff do
		private static void Draw(TrialContext trialContext,EnumDrawMode enumDrawMode,Action<ControlImageDisplay> action) {
			InDocument(trialContext,controlImageDisplay => DrawWith(controlImageDisplay,enumDrawMode,action));
		}

		private static void DrawOnMount(TrialContext trialContext,EnumDrawMode enumDrawMode,Action<ControlImageDisplay> action) {
			InMount(trialContext,controlImageDisplay => DrawWith(controlImageDisplay,enumDrawMode,action));
		}

		private static void DrawWith(ControlImageDisplay controlImageDisplay,EnumDrawMode enumDrawMode,Action<ControlImageDisplay> action) {
			controlImageDisplay.ColorFore=Color.Blue;
			controlImageDisplay.ColorTextBack=Color.White;
			controlImageDisplay.SetDrawMode(enumDrawMode);
			action(controlImageDisplay);
		}

		///<summary>Each tool that changes a drawing, on the line and on the text of the analysis.</summary>
		private static void UseOnFindings(ControlImageDisplay controlImageDisplay) {
			DrawWith(controlImageDisplay,EnumDrawMode.ChangeColor,display => {
				Mouse(display,"MouseDown",40,30);
				Mouse(display,"MouseUp",40,30);
				Mouse(display,"MouseDown",65,65);
				Mouse(display,"MouseUp",65,65);
			});
			DrawWith(controlImageDisplay,EnumDrawMode.LineEditPoints,display => Drag(display,new PointF(60,40),new PointF(70,50),new PointF(80,60)));
			DrawWith(controlImageDisplay,EnumDrawMode.Eraser,display => {
				Mouse(display,"MouseDown",40,30);
				Mouse(display,"MouseUp",40,30);
			});
		}

		private static void ClickWithShift(ControlImageDisplay controlImageDisplay,float x,float y) {
			byte[] arrayKeysWas=new byte[256];
			GetKeyboardState(arrayKeysWas);
			byte[] arrayKeys=(byte[])arrayKeysWas.Clone();
			arrayKeys[(int)Keys.ShiftKey]=0x80;
			arrayKeys[(int)Keys.ControlKey]=0;
			arrayKeys[(int)Keys.Menu]=0;
			try {
				for(int i=0;i<50 && Control.ModifierKeys!=Keys.Shift;i++) {//of this thread only; whoever types at the computer meanwhile sets it back
					SetKeyboardState(arrayKeys);
					System.Threading.Thread.Sleep(i==0 ? 0 : 20);
				}
				if(Control.ModifierKeys!=Keys.Shift) {
					throw new InvalidOperationException("Shift could not be held.");
				}
				Mouse(controlImageDisplay,"MouseDown",x,y);
				Mouse(controlImageDisplay,"MouseUp",x,y);
			}
			finally {
				SetKeyboardState(arrayKeysWas);
			}
		}

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool GetKeyboardState(byte[] arrayKeys);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool SetKeyboardState(byte[] arrayKeys);

		private static void InText(TrialContext trialContext,Action<object> action) {
			OnFrm(trialContext,nameof(FrmImageDrawEdit),action);
		}

		private static void InScale(TrialContext trialContext,string units,string scale) {
			OnFrm(trialContext,nameof(FrmImageScale),frm => {
				Type(frm,"textUnits",units);
				Type(frm,"textScale",scale);
				Type(frm,"textDecimals","1");
				Press(frm,"butSave_Click");
			});
		}

		///<summary>As a double click on the text does.</summary>
		private static void ShowText(TrialContext trialContext,ImageDraw imageDraw) {
			trialContext.Say("Saved",new FrmImageDrawEdit { ImageDrawCur=imageDraw,ZoomVal=100,SizeBitmap=new System.Windows.Size(320,240) }.ShowDialog());
			Settle();
		}

		private static List<ImageDraw> GetDrawings(TrialContext trialContext) {
			return ImageDraws.RefreshForDoc(trialContext.Keys["document"]);
		}

		private static ImageDraw GetDrawing(TrialContext trialContext,string key) {
			return GetDrawings(trialContext).Single(x => x.ImageDrawNum==trialContext.Keys[key]);
		}

		private static void SayCount(TrialContext trialContext) {
			trialContext.Say("Drawings",GetDrawings(trialContext).Count);
		}
		#endregion What staff do
	}
}

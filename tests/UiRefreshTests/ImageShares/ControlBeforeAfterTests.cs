// The slider between a before and an after: the line, its keys, its shape in any size, and which picture is drawn at which side of it. Off screen; the control's methods are called as the mouse and the keyboard call them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.ImageShares;
using UiRefreshTests.Scan;

namespace UiRefreshTests.ImageShares {
	[TestClass]
	public class ControlBeforeAfterTests {
		private static void Run(Action<ControlBeforeAfter> action) {
			StaRunner.Run(() => {
				using Bitmap bitmapBefore=new Bitmap(400,300);
				using Bitmap bitmapAfter=new Bitmap(800,600);//another size: only the frame counts
				using(Graphics g=Graphics.FromImage(bitmapBefore)) {
					g.Clear(Color.Red);
				}
				using(Graphics g=Graphics.FromImage(bitmapAfter)) {
					g.Clear(Color.Blue);
				}
				using ControlBeforeAfter controlBeforeAfter=new ControlBeforeAfter { Size=new Size(700,500),AspectRatio=4/3d };
				controlBeforeAfter.Before.Image=bitmapBefore;
				controlBeforeAfter.After.Image=bitmapAfter;
				action(controlBeforeAfter);
			});
		}

		private static Bitmap Draw(ControlBeforeAfter control) {
			Bitmap bitmap=new Bitmap(control.Width,control.Height);
			using Graphics g=Graphics.FromImage(bitmap);
			BeforeAfterPainter.Draw(g,control.GetLayout(),control.Before,control.After,control.Position,false,control.Font,Color.White,control.Moving);
			return bitmap;
		}

		private static void AssertColor(Color expected,Bitmap bitmap,double x,double y,string message) {
			Assert.AreEqual(expected.ToArgb(),bitmap.GetPixel((int)x,(int)y).ToArgb(),message);
		}

		[TestMethod]
		public void TheBeforeIsAtTheLeftOfTheLine_TheAfterAtItsRight() {
			Run(control => {
				RectangleF frame=control.GetLayout().FrameBefore;
				double y=frame.Y+10;
				foreach(double position in new[] { 0d,30,50,100 }) {
					control.Position=position;
					using Bitmap bitmap=Draw(control);
					double line=frame.X+frame.Width*position/100;
					if(position>0) {
						AssertColor(Color.Red,bitmap,line-12,y,"left of "+position);
					}
					if(position<100) {
						AssertColor(Color.Blue,bitmap,line+12,y,"right of "+position);
					}
				}
			});
		}

		///<summary>While they are on their way, or when one can't be shown: an empty place without a line and its knob.</summary>
		[TestMethod]
		public void WithoutBothPictures_ThereIsNoLine() {
			Run(control => {
				RectangleF frame=control.GetLayout().FrameBefore;
				float line=control.GetLayout().GetLine(50);
				using(Bitmap bitmap=Draw(control)) {
					AssertColor(Color.White,bitmap,line,frame.Y+10,"The line.");
				}
				control.After.Image=null;
				using(Bitmap bitmap=Draw(control)) {
					for(int y=(int)frame.Y+2;y<frame.Bottom-2;y++) {
						AssertColor(Color.Black,bitmap,line+1,y,"at "+y);
					}
				}
			});
		}

		[TestMethod]
		public void TheFrameKeepsItsShape_InAnySize_AndTheLabelsStandOutsideIt() {
			foreach(Size size in new[] { new Size(700,500),new Size(1500,400),new Size(300,900) }) {
				foreach(BeforeAfterView view in Enum.GetValues<BeforeAfterView>()) {
					BeforeAfterLayout layout=new BeforeAfterLayout(view,size,16,4/3d,4/3d);
					foreach(RectangleF frame in new[] { layout.FrameBefore,layout.FrameAfter }) {
						Assert.AreEqual(4/3d,frame.Width/frame.Height,0.02,size+" "+view);
						Assert.IsTrue(new RectangleF(PointF.Empty,size).Contains(frame),size+" "+view+" "+frame);
						Assert.IsFalse(frame.IntersectsWith(layout.LabelBefore) || frame.IntersectsWith(layout.LabelAfter),"A label on a picture: "+size+" "+view);
						Assert.IsTrue(layout.LabelBefore.Y>=0);
					}
				}
			}
			Assert.AreEqual(0,new BeforeAfterLayout(BeforeAfterView.Slider,new Size(0,0),16,1,1).FrameBefore.Width,"a window made very small");
		}

		[TestMethod]
		public void TheKnobAndTheLineGrowWithTheText() {
			BeforeAfterLayout layout100=new BeforeAfterLayout(BeforeAfterView.Slider,new Size(700,500),16,1,1);
			BeforeAfterLayout layout150=new BeforeAfterLayout(BeforeAfterView.Slider,new Size(1050,750),24,1,1);
			Assert.AreEqual(layout100.KnobRadius*1.5,layout150.KnobRadius,0.01);
			Assert.AreEqual(layout100.LineWidth*1.5,layout150.LineWidth,0.01);
		}

		[TestMethod]
		public void Keys_MoveTheLine_WithinItsEnds() {
			Run(control => {
				int countChanges=0;
				control.PositionChanged+=(sender,e) => countChanges++;
				foreach((Keys keys,double position) in new[] { (Keys.Right,51d),(Keys.Left,50),(Keys.Control|Keys.Right,60),(Keys.PageUp,70),(Keys.PageDown,60),(Keys.Control|Keys.Left,50),(Keys.Home,0),(Keys.Left,0),(Keys.End,100),
					(Keys.PageUp,100) })
				{
					Assert.IsTrue(control.PressKey(keys),keys.ToString());
					Assert.AreEqual(position,control.Position,keys.ToString());
				}
				Assert.AreEqual(8,countChanges,"At an end nothing changes.");
				Assert.IsFalse(control.PressKey(Keys.Tab));
				Assert.IsFalse(control.PressKey(Keys.A));
			});
		}

		[TestMethod]
		public void ADragBeginsAnywhereOnThePicture_AndGoesOnBesideIt() {
			Run(control => {
				RectangleF frame=control.GetLayout().FrameBefore;
				int y=(int)frame.Y+20;
				control.Press(new Point((int)(frame.X+frame.Width/4),y));
				Assert.AreEqual(25,control.Position,0.5);
				control.Drag(new Point((int)(frame.X+frame.Width*3/4),y+600));
				Assert.AreEqual(75,control.Position,0.5);
				control.Drag(new Point(5000,y));
				Assert.AreEqual(100,control.Position);
			});
			Run(control => {
				control.Press(new Point(2,1));//above the picture
				control.Drag(new Point(200,200));
				Assert.AreEqual(50,control.Position,"A drag that began beside the picture moves nothing.");
			});
		}

		[TestMethod]
		public void WhileAPictureIsMoved_TheMouseAndTheKeysMoveIt_AndTheLineOnlyByItself() {
			Run(control => {
				List<FrameDraggedEventArgs> listDragged=new List<FrameDraggedEventArgs>();
				control.FrameDragged+=(sender,e) => listDragged.Add(e);
				control.Moving=MovingPart.After;
				BeforeAfterLayout layout=control.GetLayout();
				Point point=new Point((int)(layout.FrameBefore.X+50),(int)layout.FrameBefore.Y+20);
				control.Press(point);
				control.Drag(new Point(point.X+60,point.Y));
				control.Drag(new Point(point.X+60,point.Y+30));
				Assert.AreEqual(50,control.Position,"The line stays.");
				Assert.AreEqual(60/layout.FrameBefore.Width,listDragged.Sum(x => x.U),1e-6);
				Assert.AreEqual(30/layout.FrameBefore.Width,listDragged.Sum(x => x.V),1e-6,"In parts of the width, also downwards.");
				Assert.IsTrue(control.PressKey(Keys.Up));
				Assert.IsTrue(listDragged.Last().V<0 && listDragged.Last().U==0);
			});
			Run(control => {
				control.Moving=MovingPart.After;
				control.FrameDragged+=(sender,e) => Assert.Fail("The line was held.");
				BeforeAfterLayout layout=control.GetLayout();
				control.Press(new Point((int)layout.GetLine(50),(int)layout.FrameBefore.Y+20));
				control.Drag(new Point((int)layout.GetLine(80),(int)layout.FrameBefore.Y+20));
				Assert.AreEqual(80,control.Position,0.5);
			});
		}

		[TestMethod]
		public void ACornerOfTheFrame_IsDragged_TheOneAcrossStays() {
			foreach(bool isFree in new[] { false,true }) {
				Run(control => {
					List<FrameCutEventArgs> listCut=new List<FrameCutEventArgs>();
					control.FrameCut+=(sender,e) => listCut.Add(e);
					control.Moving=MovingPart.Both;
					control.IsShapeFree=isFree;
					RectangleF frame=control.GetLayout().FrameBefore;
					control.Press(new Point((int)frame.Right-3,(int)frame.Bottom-3));
					control.Drag(new Point((int)(frame.X+frame.Width/2),(int)(frame.Y+frame.Height*0.3)));
					Assert.AreEqual(0,listCut.Count,"Only once it is let go.");
					control.Release();
					FrameCutEventArgs frameCut=listCut.Single();
					Assert.AreEqual(0.5,frameCut.Factor,0.01);
					Assert.AreEqual(-0.25,frameCut.U,0.01,"The upper left corner stays.");
					Assert.AreEqual(isFree ? 0.5/(0.3*0.75) : 4/3d,frameCut.AspectRatio,0.03,isFree ? "any shape" : "its own shape");
					Assert.AreEqual(50,control.Position);
				});
			}
		}

		[TestMethod]
		public void MarkingAPlace_GivesItInPartsOfTheWholePicture_MirroredToo() {
			Run(control => {
				List<PointMarkedEventArgs> listMarked=new List<PointMarkedEventArgs>();
				control.PointMarked+=(sender,e) => listMarked.Add(e);
				control.View=BeforeAfterView.Points;
				control.Before.Frame=new ComparisonFrame(0.3,0.3,0.2,15,false);//where the frame lies does not matter: the whole picture shows
				control.After.Frame=new ComparisonFrame(0.3,0.3,0.2,15,true);
				foreach(BeforeAfterSide side in new[] { BeforeAfterSide.Before,BeforeAfterSide.After }) {
					RectangleF frame=control.GetLayout().GetFrame(side);
					control.Press(new Point((int)(frame.X+frame.Width/4),(int)(frame.Y+frame.Height/2)));
				}
				Assert.AreEqual(BeforeAfterSide.Before,listMarked[0].Side);
				Assert.AreEqual(0.25,listMarked[0].X,0.01);
				Assert.AreEqual(0.5,listMarked[0].Y,0.01);
				Assert.AreEqual(BeforeAfterSide.After,listMarked[1].Side);
				Assert.AreEqual(0.75,listMarked[1].X,0.01,"The picture shows mirrored.");
				Assert.IsFalse(control.PressKey(Keys.Right));
			});
		}

		[TestMethod]
		public void WhatAPictureDoesNotFill_IsBlack() {
			Run(control => {
				control.After.Frame=new ComparisonFrame(0,0.5,1,0,false);//its left half lies beside the picture
				control.Position=0;
				using Bitmap bitmap=Draw(control);
				RectangleF frame=control.GetLayout().FrameAfter;
				AssertColor(Color.Black,bitmap,frame.X+frame.Width/4,frame.Y+20,"beside the picture");
				AssertColor(Color.Blue,bitmap,frame.X+frame.Width*3/4,frame.Y+20,"on it");
			});
		}

		[TestMethod]
		public void ForAScreenReader_ItIsASliderWithAValue() {
			Run(control => {
				Assert.AreEqual(AccessibleRole.Slider,control.AccessibilityObject.Role);
				control.Position=70;
				Assert.AreEqual("70%",control.AccessibilityObject.Value);
				control.AccessibilityObject.Value="20%";
				Assert.AreEqual(20,control.Position);
				control.Position=0;
				Assert.AreEqual("Only After",control.AccessibilityObject.Value);
			});
		}
	}
}

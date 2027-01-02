// Where the frame of a before and after lies on a picture: the specification's formula on known places, and what moving, zooming, turning and mirroring make of it. No window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.ImageShares;

namespace UiRefreshTests.ImageShares {
	[TestClass]
	public class ComparisonFrameTests {
		private static readonly Size _size=new Size(1000,800);

		private static void AssertAt(double x,double y,(double x,double y) actual,string message="") {
			Assert.AreEqual(x,actual.x,1e-6,message+" x");
			Assert.AreEqual(y,actual.y,1e-6,message+" y");
		}

		[TestMethod]
		public void ToPicture_IsTheSpecificationsFormula() {
			ComparisonFrame frame=new ComparisonFrame(0.5,0.25,0.4,0,false);
			AssertAt(500,200,frame.ToPicture(0,0,_size),"the middle");
			AssertAt(700,300,frame.ToPicture(0.5,0.25,_size),"right and down");
			AssertAt(300,300,frame.Flipped().ToPicture(0.5,0.25,_size),"mirrored");
			//A quarter turn clockwise: what was to the right of the middle is now below it.
			AssertAt(500,400,frame.With(x => x.Degrees=90).ToPicture(0.5,0,_size),"turned");
			AssertAt(500,0,frame.With(x => x.Degrees=90).Flipped().ToPicture(0.5,0,_size),"turned and mirrored");
		}

		[TestMethod]
		public void ToFrame_IsTheWayBack_AndTheMatrixDrawsTheSame() {
			RectangleF rectangle=new RectangleF(20,30,600,450);
			foreach(ComparisonFrame frame in new[] { ComparisonFrame.Whole(),new ComparisonFrame(0.4,0.6,0.35,17,false),new ComparisonFrame(0.4,0.6,1.7,-23,true) }) {
				(double x,double y)=frame.ToPicture(0.2,-0.1,_size);
				(double u,double v)=frame.ToFrame(x,y,_size);
				Assert.AreEqual(0.2,u,1e-9,frame.ToString());
				Assert.AreEqual(-0.1,v,1e-9,frame.ToString());
				using Matrix matrix=frame.GetMatrix(_size,rectangle);
				PointF[] arrayPoints={ new PointF((float)x,(float)y) };
				matrix.TransformPoints(arrayPoints);
				Assert.AreEqual(320+0.2*600,arrayPoints[0].X,0.05,frame.ToString());
				Assert.AreEqual(255-0.1*600,arrayPoints[0].Y,0.05,frame.ToString());
			}
		}

		[TestMethod]
		public void Moved_WhatLayThereFollowsThePointer() {
			foreach(ComparisonFrame frame in new[] { new ComparisonFrame(0.5,0.5,0.4,0,false),new ComparisonFrame(0.45,0.5,0.4,30,false),new ComparisonFrame(0.45,0.5,0.4,-30,true) }) {
				(double x,double y)=frame.ToPicture(0.1,0.05,_size);
				(double u,double v)=frame.Moved(0.07,-0.02,_size).ToFrame(x,y,_size);
				Assert.AreEqual(0.17,u,1e-9,frame.ToString());
				Assert.AreEqual(0.03,v,1e-9,frame.ToString());
			}
			ComparisonFrame frameFar=ComparisonFrame.Whole().Moved(5,5,_size);
			Assert.AreEqual(0,frameFar.X,"The picture can't be dragged away altogether.");
			Assert.AreEqual(0,frameFar.Y);
		}

		[TestMethod]
		public void Zoomed_Turned_Flipped_KeepTheMiddle() {
			ComparisonFrame frame=new ComparisonFrame(0.4,0.6,0.5,10,false);
			(double x,double y)=frame.ToPicture(0.1,0,_size);
			(double u,double v) larger=frame.Zoomed(2).ToFrame(x,y,_size);
			Assert.AreEqual(0.2,larger.u,1e-9,"Twice as large: twice as far from the middle.");
			foreach(ComparisonFrame frameStart in new[] { frame,frame.Flipped() }) {
				(x,y)=frameStart.ToPicture(0.1,0,_size);
				(double u,double v) turned=frameStart.Turned(90).ToFrame(x,y,_size);
				Assert.AreEqual(0,turned.u,1e-9,"Clockwise as one sees it, mirrored or not.");
				Assert.AreEqual(0.1,turned.v,1e-9);
				(double u,double v) flipped=frameStart.Flipped().ToFrame(x,y,_size);
				Assert.AreEqual(-0.1,flipped.u,1e-9);
				Assert.AreEqual(0,flipped.v,1e-9);
			}
			Assert.AreEqual(ComparisonFrame.WidthMin,frame.Zoomed(1e9).Width);
			Assert.AreEqual(ComparisonFrame.WidthMax,frame.Zoomed(1e-9).Width);
			Assert.IsTrue(Math.Abs(frame.Turned(-175).Degrees)<=180,"The specification's limit.");
		}

		[TestMethod]
		public void Reframed_BothPicturesStayLinedUp() {
			ComparisonFrame before=new ComparisonFrame(0.5,0.5,0.8,0,false);
			ComparisonFrame after=new ComparisonFrame(0.45,0.55,0.6,7,true);
			Size sizeAfter=new Size(900,700);
			(double x,double y) placeBefore=before.ToPicture(0.1,-0.05,_size);
			(double x,double y) placeAfter=after.ToPicture(0.1,-0.05,sizeAfter);
			(double u,double v) newBefore=before.Reframed(0.2,0.1,0.5,_size).ToFrame(placeBefore.x,placeBefore.y,_size);
			(double u,double v) newAfter=after.Reframed(0.2,0.1,0.5,sizeAfter).ToFrame(placeAfter.x,placeAfter.y,sizeAfter);
			Assert.AreEqual(-0.2,newBefore.u,1e-9,"0.1 beside the new middle, in a frame half as wide");
			Assert.AreEqual(-0.3,newBefore.v,1e-9);
			Assert.AreEqual(newBefore.u,newAfter.u,1e-9);
			Assert.AreEqual(newBefore.v,newAfter.v,1e-9);
		}

		[TestMethod]
		public void GetUnfilled_IsThePartThatStaysBlack() {
			Assert.AreEqual(0,ComparisonFrame.Whole().GetUnfilled(1000/800d,_size),"the whole picture in its own shape");
			Assert.AreEqual(0,new ComparisonFrame(0.5,0.5,0.5,20,true).GetUnfilled(4/3d,_size),"well inside");
			Assert.AreEqual(0.5,new ComparisonFrame(0,0.5,0.4,0,false).GetUnfilled(4/3d,_size),1e-9,"half beside it");
			Assert.AreEqual(0.75,new ComparisonFrame(0,0,0.4,0,true).GetUnfilled(4/3d,_size),1e-9,"at a corner");
			Assert.AreEqual(0.5,new ComparisonFrame(0,0.5,0.1,45,false).GetUnfilled(1,_size),1e-9,"turned, its middle on the edge");
		}
	}
}

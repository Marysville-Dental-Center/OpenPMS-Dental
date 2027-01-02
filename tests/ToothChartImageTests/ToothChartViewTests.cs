// VIEW-DRAG (docs/specs/tooth-chart-view.md): the chart on the screen seen from another side. The arithmetic, the scene, the quick picture and the mouse, without a database and without WPF's rendering, so that
// they hold in a session where WPF draws nothing.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using SparksToothChart;
using SparksToothChart.Wpf3D;

namespace ToothChartImageTests {
	[TestClass]
	public class ToothChartViewTests {
		private static readonly Size _size=new Size(410,307);

		private static ToothChartView MakeView(float tilt,float turn,bool isTongueSide=false) {
			ToothChartView view=new ToothChartView { IsTongueSide=isTongueSide };
			view.SetAngles(tilt,turn);
			return view;
		}

		private static void Drag(ToothChartView view,Size size,Point from,Point to) {
			view.StartDrag(from,size);
			view.DragTo(to,size);
			view.EndDrag();
		}

		#region Arithmetic
		[TestMethod]
		public void Drag_TheArchUnderTheHandFollowsIt_BothShowTheSameSide() {
			ToothChartView view=new ToothChartView();
			Drag(view,_size,new Point(200,80),new Point(200,30));
			Assert.IsTrue(view.Tilt>0,"An upper tooth pushed up shows its chewing surface.");
			Assert.AreEqual(0f,view.Turn);
			float tilt=view.Tilt;
			view.Reset();
			Drag(view,_size,new Point(200,230),new Point(200,280));
			Assert.AreEqual(tilt,view.Tilt,0.001f,"So does a lower tooth pulled down.");
			view.Reset();
			Drag(view,_size,new Point(200,230),new Point(260,230));
			Assert.IsTrue(view.Turn>0);
			Assert.AreEqual(0f,view.Tilt);
			view.GetRotationFacial(true).TransformCoordinate(0,0,5,out float x,out _,out _);
			Assert.IsTrue(x>0,"The front of a tooth goes to the right with the hand.");
			view.SetAngles(40,0);
			view.GetRotationFacial(true).TransformCoordinate(0,-5,0,out _,out _,out float zUpper);
			view.GetRotationFacial(false).TransformCoordinate(0,5,0,out _,out _,out float zLower);
			Assert.IsTrue(zUpper>1 && Math.Abs(zUpper-zLower)<0.001f,"The chewing surfaces of both arches come to the front alike: "+zUpper+", "+zLower);
		}

		[TestMethod]
		public void Drag_StopsAtTheLimits_AndComesBackFromThereAtOnce() {
			ToothChartView view=new ToothChartView();
			view.StartDrag(new Point(200,250),_size);
			view.DragTo(new Point(2000,5000),_size);
			Assert.AreEqual(ToothChartView.TILT_MAXIMUM,view.Tilt);
			Assert.AreEqual(ToothChartView.TURN_MAXIMUM,view.Turn);
			view.DragTo(new Point(200,250),_size);
			Assert.IsFalse(view.IsChanged,"Back where the drag began is back at the view it began with.");
			view.DragTo(new Point(-5000,-5000),_size);
			Assert.AreEqual(ToothChartView.TILT_MINIMUM,view.Tilt);
			Assert.AreEqual(-ToothChartView.TURN_MAXIMUM,view.Turn);
			view.EndDrag();
			view.StartDrag(new Point(0,0),Size.Empty);
			view.DragTo(new Point(10,10),Size.Empty);//no size yet: nothing to measure by
			Assert.AreEqual(ToothChartView.TILT_MINIMUM,view.Tilt);
		}

		[TestMethod]
		public void Drag_SmallMovementsSnapBack_EachDirectionByItself() {
			ToothChartView view=new ToothChartView();
			Drag(view,_size,new Point(200,230),new Point(206,235));
			Assert.IsFalse(view.IsChanged,"An unsteady hand");
			Drag(view,_size,new Point(200,230),new Point(206,290));
			Assert.IsTrue(view.Tilt>20);
			Assert.AreEqual(0f,view.Turn,"Tilted straight");
		}

		[TestMethod]
		public void Drag_TheSameShareOfTheChart_IsTheSameAngleAtEverySize() {
			ToothChartView view=new ToothChartView();
			ToothChartView viewBig=new ToothChartView();
			Drag(view,_size,new Point(100,200),new Point(150,230));
			Drag(viewBig,new Size(1640,1228),new Point(400,800),new Point(600,920));
			Assert.AreEqual(view.Tilt,viewBig.Tilt,0.01f);
			Assert.AreEqual(view.Turn,viewBig.Turn,0.01f);
		}

		///<summary>Each tooth keeps its place and its mesial side; what was behind is in front, in both rows and in both directions of a turn.</summary>
		[TestMethod]
		public void TongueSide_IsMirrored_AndBothRowsTurnToTheSameSide() {
			ToothChartView view=MakeView(0,0,isTongueSide:true);
			Assert.IsTrue(view.IsChanged && view.IsAngleChanged);
			view.GetRotationFacial(true).TransformCoordinate(3,2,-5,out float x,out float y,out float z);
			Assert.AreEqual(new Tuple<float,float,float>(3,2,5),new Tuple<float,float,float>(x,y,z));
			view.SetAngles(0,30);
			view.GetRotationFacial(true).TransformCoordinate(0,0,-5,out float xFront,out _,out _);
			view.GetRotationOcclusal().TransformCoordinate(0,0,-5,out float xOcclusal,out _,out _);
			Assert.IsTrue(xFront>1 && Math.Abs(xFront-xOcclusal)<0.001f,xFront+", "+xOcclusal);
			view.Reset();
			Assert.IsFalse(view.IsTongueSide);
		}

		[TestMethod]
		public void Zoom_WhatIsUnderThePointer_StaysThere_BetweenTheUsualSizeAndFourTimes() {
			ToothChartView view=new ToothChartView();
			Point point=new Point(300,90);
			Assert.IsFalse(view.ZoomAt(point,_size,-1),"Never smaller than usual");
			for(int i=1;i<=3;i++) {
				Assert.IsTrue(view.ZoomAt(point,_size,1));
				Point pointUnzoomed=view.GetPointUnzoomed(point,_size);
				Assert.IsTrue(Math.Abs(pointUnzoomed.X-point.X)<=1 && Math.Abs(pointUnzoomed.Y-point.Y)<=1,i+" notches: "+pointUnzoomed);
			}
			Assert.AreEqual(1.953f,view.Zoom,0.01f);
			Assert.IsTrue(view.IsChanged && !view.IsAngleChanged,"What is drawn by hand is zoomed with the rest.");
			view.ZoomAt(point,_size,50);
			Assert.AreEqual(ToothChartView.ZOOM_MAXIMUM,view.Zoom);
			Assert.IsFalse(view.ZoomAt(point,_size,1));
			for(int i=0;i<5;i++) {
				view.ZoomAt(new Point(0,0),_size,-1);
			}
			Assert.IsTrue(view.Zoom>1);
			view.ZoomAt(new Point(0,0),_size,-1);
			Assert.IsFalse(view.IsChanged,"All the way back is the normal view: "+view.Zoom);
			Assert.AreEqual(new Rectangle(Point.Empty,_size),view.GetPart(_size));
			Assert.IsFalse(view.ZoomAt(point,Size.Empty,1));
		}

		[TestMethod]
		public void Move_GoesWithTheHand_AsFarAsTheEdge() {
			ToothChartView view=new ToothChartView();
			view.ZoomAt(new Point(205,153),_size,4);
			Rectangle rectangleBefore=view.GetPart(_size);
			view.StartMove(new Point(100,100));
			view.MoveTo(new Point(130,80),_size);
			Rectangle rectangle=view.GetPart(_size);
			Assert.IsTrue(Math.Abs(rectangleBefore.X-rectangle.X-30)<=1 && Math.Abs(rectangle.Y-rectangleBefore.Y-20)<=1,rectangleBefore+" "+rectangle);
			view.MoveTo(new Point(9000,9000),_size);
			Assert.AreEqual(Point.Empty,view.GetPart(_size).Location);
			view.MoveTo(new Point(-9000,-9000),_size);
			Assert.AreEqual(new Point(view.GetSizeZoomed(_size)),new Point(view.GetPart(_size).Right,view.GetPart(_size).Bottom));
			Assert.AreEqual(new Point(_size.Width-1,_size.Height-1),view.GetPointUnzoomed(new Point(_size.Width-1,_size.Height-1),_size));
		}

		///<summary>Zoomed on the lower arch, the whole window shows lower teeth: a drag in its upper half is still one on a lower tooth.</summary>
		[TestMethod]
		public void Drag_OnAZoomedChart_KnowsTheArchThatIsSeen() {
			ToothChartView view=new ToothChartView();
			view.ZoomAt(new Point(200,306),_size,5);
			Drag(view,_size,new Point(200,20),new Point(200,80));
			Assert.IsTrue(view.Tilt>10,"Pulled down, a lower tooth shows its chewing surface.");
		}
		#endregion Arithmetic

		#region Scene
		///<summary>Prints, sheets, saved pictures and the dashboard build their scene without a view: nothing of it may differ from before, and neither may the chart on the screen that nobody has turned.</summary>
		[TestMethod]
		public void Scene_NormalView_IsTheSceneWithoutAView() {
			StaRunner.Run(() => {
				int count=0;
				foreach(ChartScene scene in WpfCharts.GetChartScenes()) {
					using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(ChartScenes.SizeModule.Size);
					ChartScenes.Prepare(WpfCharts.CreateRelay(wrapper),scene,ChartColorSet.Module);
					ToothScene toothScene=ToothSceneBuilder.Build(wrapper.TcData);
					ToothScene toothSceneView=ToothSceneBuilder.Build(wrapper.TcData,new ToothChartView());
					Assert.AreEqual(toothScene.Describe(),toothSceneView.Describe(),scene.Name);
					Assert.IsTrue(toothScene.IsSame3DLayer(toothSceneView),scene.Name);
					count++;
				}
				Assert.IsTrue(count>50);
			});
		}

		[TestMethod]
		public void Scene_Turned_NumbersAndMarksStay_WhatWasDrawnByHandIsLeftOut() {
			StaRunner.Run(() => {
				using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(ChartScenes.SizeModule.Size);
				ToothChartRelay relay=WpfCharts.CreateRelay(wrapper);
				ChartScenes.Prepare(relay,ChartScenes.Get("restored-adult"),ChartColorSet.Module);
				wrapper.SetWatch("5",Color.Red);
				relay.SetSelected("8",true);
				relay.SetSealant("3",Color.Blue);
				relay.SetSealant("30",Color.Blue);
				relay.AddDrawingSegment(new ToothInitial { DrawingSegment="10,10;50,50",ColorDraw=Color.Blue });
				wrapper.TcData.ListFreeTexts.Add(new ToothChartFreeText("Note",new PointF(100,100),Color.Blue,1));
				Assert.IsTrue(wrapper.HasDrawings);
				List<ToothSceneItem2D> listNormal=ToothSceneBuilder.Build(wrapper.TcData).Items2D.ToList();
				List<ToothSceneItem2D> listTurned=ToothSceneBuilder.Build(wrapper.TcData,MakeView(40,-30)).Items2D.ToList();
				bool IsDrawn(ToothSceneItem2D item) => item.Source.StartsWith("drawing") || item.Source.StartsWith(ToothSceneBuilder.SourceFreeText);
				Assert.AreEqual(2,listNormal.Count(IsDrawn));
				Assert.AreEqual(0,listTurned.Count(IsDrawn));
				bool IsFixed(ToothSceneItem2D item) => item.Source.StartsWith("number") || item.Source.StartsWith("sealant") || item.Source.StartsWith("watch") || item.Source.StartsWith("highlight") || item.Source==ToothSceneBuilder.SourceCentreLine;
				string Describe(ToothSceneItem2D item) => item.Source+" "+item.Origin+" "+string.Join(";",item.Polygons.SelectMany(x => x).Select(x => x.ToString()));
				CollectionAssert.AreEqual(listNormal.Where(IsFixed).Select(Describe).ToList(),listTurned.Where(IsFixed).Select(Describe).ToList());
				Assert.IsTrue(listTurned.Count(IsFixed)>34 && listTurned.Count(x => x.Source.StartsWith("sealant"))>=2);
			});
		}

		///<summary>A root canal's line and an extraction's X are flat bands. Turned with the tooth they would be seen from their edge; they keep their width.</summary>
		[TestMethod]
		public void Scene_Turned_LinesOfATooth_KeepTheirWidth() {
			StaRunner.Run(() => {
				using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(ChartScenes.SizeModule.Size);
				ToothChartRelay relay=WpfCharts.CreateRelay(wrapper);
				relay.ResetTeeth();
				relay.SetRCT("19",Color.Blue);
				relay.SetBigX("1",Color.Red);
				double GetWidth(ToothSceneItem2D item) {//across the end of its first band
					PointF[] points=item.Polygons[0];
					return Math.Sqrt(Math.Pow(points[1].X-points[2].X,2)+Math.Pow(points[1].Y-points[2].Y,2));
				}
				foreach(string source in new[] { "root canal of 19","big X of 1" }) {
					double widthNormal=GetWidth(ToothSceneBuilder.Build(wrapper.TcData).Items2D.First(x => x.Source==source));
					double widthTurned=GetWidth(ToothSceneBuilder.Build(wrapper.TcData,MakeView(70,65)).Items2D.First(x => x.Source==source));
					Assert.AreEqual(widthNormal,widthTurned,0.1,source);
				}
			});
		}
		#endregion Scene

		#region Zoomed
		///<summary>What is seen of the zoomed chart is, pixel for pixel, a part of the chart at that size: teeth, numbers, marks and drawings.</summary>
		[TestMethod]
		public void Scene_Zoomed_IsAPartOfTheLargerChart() {
			StaRunner.Run(() => {
				foreach(string name in new[] { "restored-adult","drawing-segments","mixed-dentition","ortho-mode-hardware" }) {
					using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(_size);
					ChartScenes.Prepare(WpfCharts.CreateRelay(wrapper),ChartScenes.Get(name),ChartColorSet.Module);
					ToothChartView view=new ToothChartView();
					view.ZoomAt(new Point(300,200),_size,3);
					view.StartMove(Point.Empty);
					view.MoveTo(new Point(13,-7),_size);
					Rectangle rectangle=view.GetPart(_size);
					Assert.IsTrue(rectangle.X>50 && rectangle.Y>50);
					using Bitmap bitmap=ToothQuickRenderer.Render(ToothSceneBuilder.Build(wrapper.TcData,view)).ToBitmap();
					Assert.AreEqual(_size,wrapper.TcData.SizeControl,"The data is as it was.");
					using ToothChartWrapper wrapperLarge=WpfCharts.CreateWrapper(view.GetSizeZoomed(_size));
					ChartScenes.Prepare(WpfCharts.CreateRelay(wrapperLarge),ChartScenes.Get(name),ChartColorSet.Module);
					using Bitmap bitmapLarge=ToothQuickRenderer.Render(ToothSceneBuilder.Build(wrapperLarge.TcData)).ToBitmap();
					using Bitmap bitmapPart=bitmapLarge.Clone(rectangle,bitmapLarge.PixelFormat);
					byte[] arrayPixels=ChartImageCompare.GetPixelsArgb(bitmap);
					byte[] arrayPixelsPart=ChartImageCompare.GetPixelsArgb(bitmapPart);
					int countDifferent=Enumerable.Range(0,arrayPixels.Length).Count(i => Math.Abs(arrayPixels[i]-arrayPixelsPart[i])>12);
					Assert.IsTrue(countDifferent<arrayPixels.Length/500,name+": "+countDifferent+" of "+arrayPixels.Length+" values differ.");//an edge that falls between two points
				}
			});
		}
		#endregion Zoomed

		#region Tongue side
		private static int CountPoints(ToothChartWrapper wrapper,string toothId,string surfaces,bool isTongueSide) {
			wrapper.ResetTeeth();
			if(Tooth.IsPrimary(toothId)) {
				wrapper.SetPrimary(Tooth.PriToPerm(toothId));
			}
			wrapper.SetSurfaceColors(toothId,surfaces,Color.Red);
			ToothScene scene=ToothSceneBuilder.Build(wrapper.TcData,MakeView(0,0,isTongueSide));
			List<ToothSceneItem3D> listItems=scene.Items3D.Where(x => x.Source==toothId+" facial").ToList();
			using Bitmap bitmap=ToothQuickRenderer.Render(new ToothScene(scene.Size,Color.White,false,scene.WidthProjection,scene.HeightProjection,listItems,new List<ToothSceneItem2D>())).ToBitmap();
			byte[] arrayPixels=ChartImageCompare.GetPixelsArgb(bitmap);
			return Enumerable.Range(0,arrayPixels.Length/4).Count(i => arrayPixels[i*4+2]>90 && arrayPixels[i*4+2]>arrayPixels[i*4+1]*3);
		}

		///<summary>What the view is for: the lingual surfaces are in the front row, and the facial ones are not.</summary>
		[TestMethod]
		public void TongueSide_ShowsWhatIsOnTheTongueSide() {
			StaRunner.Run(() => {
				using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(ChartScenes.SizeModule.Size);
				foreach(string toothId in Enumerable.Range(1,32).Select(x => x.ToString()).Concat(new[] { "A","E","K","P" })) {
					Assert.IsTrue(CountPoints(wrapper,toothId,"L",true)>15,toothId+" L: "+CountPoints(wrapper,toothId,"L",true));
					Assert.IsTrue(CountPoints(wrapper,toothId,"L5",true)>15,toothId+" L5: "+CountPoints(wrapper,toothId,"L5",true));
					Assert.AreEqual(0,CountPoints(wrapper,toothId,"V",true),toothId+" V");
					Assert.IsTrue(CountPoints(wrapper,toothId,"V",false)>15,toothId+" V, from the front");
				}
			});
		}

		///<summary>Seen from the tongue nothing hides the lingual Class V band, and it need not be as high as in the normal view (ToothGraphic.PREFIX_TONGUE_SIDE). The row of chewing surfaces keeps it as it is.</summary>
		[TestMethod]
		public void TongueSide_TheClassVBand_IsHalfAsHigh_InTheFrontRowAlone() {
			StaRunner.Run(() => {
				using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(ChartScenes.SizeModule.Size);
				wrapper.ResetTeeth();
				foreach(string toothId in new[] { "3","8","14","21","28","30" }) {
					ToothGraphic toothGraphic=new ToothGraphic(toothId);
					ToothGraphic toothGraphicTongue=ToothGraphic.CreateModel(ToothGraphic.PREFIX_TONGUE_SIDE+toothId);
					float GetReach(ToothGraphic model) => model.Groups.Where(x => x.GroupType.ToString().EndsWith("LV")).SelectMany(x => x.Faces).SelectMany(x => x.IndexList).Max(x =>
						(ToothGraphic.IsMaxillary(toothId) ? -1 : 1)*model.VertexNormals[x].Vertex.Y);
					Assert.AreEqual(GetReach(toothGraphic)/2,GetReach(toothGraphicTongue),0.05f,toothId);
					foreach(ToothGroup group in toothGraphic.Groups.Where(x => x.Faces.Count>0)) {
						int index=toothGraphicTongue.GetIndexOfSameGroup(toothGraphic,toothGraphic.Groups.IndexOf(group));
						Assert.IsTrue(index<0 || toothGraphicTongue.Groups[index].GroupType==group.GroupType);
						Assert.IsTrue(index>=0 || group.GroupType.ToString().EndsWith("LV"),toothId+" "+group.GroupType);
					}
				}
				ToothScene scene=ToothSceneBuilder.Build(wrapper.TcData,MakeView(0,0,true));
				Assert.IsTrue(scene.Items3D.Where(x => x.Source.EndsWith("facial")).All(x => x.ToothId.StartsWith(ToothGraphic.PREFIX_TONGUE_SIDE) && x.IsReversed));
				Assert.IsTrue(scene.Items3D.Where(x => x.Source.EndsWith("occlusal")).All(x => !x.ToothId.StartsWith(ToothGraphic.PREFIX_TONGUE_SIDE) && !x.IsReversed));
			});
		}
		#endregion Tongue side

		#region Quick picture
		///<summary>It stands in for the chart's own picture while the hand moves: the recorded pictures of WPF, within what smoother edges and another way of writing numbers give.</summary>
		[TestMethod]
		public void QuickPicture_LooksLikeTheChartsOwn() {
			StaRunner.Run(() => {
				foreach(string name in new[] { "restored-adult","treatment-plan","mixed-dentition" }) {
					ChartScene scene=ChartScenes.Get(name);
					using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(ChartScenes.SizeModule.Size);
					ChartScenes.Prepare(WpfCharts.CreateRelay(wrapper),scene,ChartColorSet.Module);
					using Bitmap bitmap=ToothQuickRenderer.Render(ToothSceneBuilder.Build(wrapper.TcData)).ToBitmap();
					string path=Path.Combine(WpfCharts.BaselinesWpfNet10X64,ChartScenes.SizeModule.FolderName,name+".png");
					Assert.IsTrue(File.Exists(path),path);
					using Bitmap bitmapOwn=new Bitmap(path);
					double sum=0;
					for(int y=0;y<bitmap.Height;y++) {
						for(int x=0;x<bitmap.Width;x++) {
							Color color=bitmap.GetPixel(x,y);
							Color colorOwn=bitmapOwn.GetPixel(x,y);
							sum+=(Math.Abs(color.R-colorOwn.R)+Math.Abs(color.G-colorOwn.G)+Math.Abs(color.B-colorOwn.B))/3.0;
						}
					}
					double mean=sum/bitmap.Width/bitmap.Height;
					Console.WriteLine(name+": "+mean.ToString("0.00")+" of 255");
					Assert.IsTrue(mean<3,name+": the mean difference is "+mean+" of 255.");
				}
			});
		}

		///<summary>"A click must hit the tooth that is seen": where the picture shows a tooth alone differently from the background, the tooth at that point is that one; and with all teeth, each point belongs to one that is
		///there when it is alone.</summary>
		[TestMethod]
		public void QuickPicture_TheToothAtAPoint_IsTheOneThatIsSeen() {
			StaRunner.Run(() => {
				using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(ChartScenes.SizeModule.Size);
				ToothChartRelay relay=WpfCharts.CreateRelay(wrapper);
				foreach(ToothChartView view in new[] { MakeView(0,0),MakeView(45,0),MakeView(30,60),MakeView(-20,-50),MakeView(0,0,true),MakeView(40,30,true) }) {
					relay.ResetTeeth();
					ToothScene sceneAll=ToothSceneBuilder.Build(wrapper.TcData,view);
					ToothQuickPicture pictureAll=ToothQuickRenderer.Render(sceneAll);
					foreach(string toothId in new[] { "1","3","8","14","20","25","30" }) {
						List<ToothSceneItem3D> listItems=sceneAll.Items3D.Where(x => x.ToothId==toothId || x.ToothId==ToothGraphic.PREFIX_TONGUE_SIDE+toothId).ToList();
						ToothScene sceneAlone=new ToothScene(sceneAll.Size,sceneAll.ColorBackground,false,sceneAll.WidthProjection,sceneAll.HeightProjection,listItems,new List<ToothSceneItem2D>());
						ToothQuickPicture pictureAlone=ToothQuickRenderer.Render(sceneAlone);
						using Bitmap bitmapAlone=pictureAlone.ToBitmap();
						int countSeen=0;
						for(int y=1;y<_size.Height-1;y++) {
							for(int x=1;x<_size.Width-1;x++) {
								Point point=new Point(x,y);
								bool isHere=bitmapAlone.GetPixel(x,y).ToArgb()!=sceneAll.ColorBackground.ToArgb();
								string toothAlone=pictureAlone.GetToothAt(point);
								Assert.IsTrue(toothAlone=="" || (isHere && toothAlone==toothId),toothId+" at "+point);
								if(pictureAll.GetToothAt(point)==toothId) {
									Assert.AreEqual(toothId,toothAlone,"Seen among all at "+point+", and not there when it is alone");
									countSeen++;
								}
							}
						}
						Assert.IsTrue(countSeen>300,toothId+" is seen at "+countSeen+" points.");
					}
				}
			});
		}
		#endregion Quick picture

		#region Places
		///<summary>What a chart can hold at its edges: every tooth, then with implants, extractions and watches on all, with third molars and then with permanent teeth not yet through.</summary>
		private static IEnumerable<Tuple<string,ToothQuickPicture>> GetFullCharts(ToothChartWrapper wrapper) {
			string[] arrayTeeth=Enumerable.Range(1,32).Select(x => x.ToString()).ToArray();
			foreach(string name in new[] { "teeth","implants","extractions","watches","third molars not through","third molars moved away","primary teeth" }) {
				wrapper.ResetTeeth();
				foreach(string toothId in arrayTeeth) {
					if(name=="implants") {
						wrapper.SetMissing(toothId);
						wrapper.SetImplant(toothId,Color.Gray);
					}
					if(name=="extractions") {
						wrapper.SetBigX(toothId,Color.Red);
					}
					if(name=="watches") {
						wrapper.SetWatch(toothId,Color.Red);
					}
					if(name=="third molars not through" && (toothId=="1" || toothId=="16" || toothId=="17" || toothId=="32")) {
						wrapper.MoveTooth(toothId,0,0,0,0,-12,0);
					}
					if(name=="third molars moved away" && (toothId=="1" || toothId=="16" || toothId=="17" || toothId=="32")) {
						wrapper.MoveTooth(toothId,0,0,0,-5,0,0);
					}
					if(name=="primary teeth" && Tooth.PermToPri(toothId)!="") {
						wrapper.SetPrimary(toothId);
					}
				}
				yield return Tuple.Create(name,ToothQuickRenderer.Render(ToothSceneBuilder.Build(wrapper.TcData)));
			}
		}

		private static int CountCovered(ToothQuickPicture picture,Rectangle rectangle,Color colorBackground) {
			using Bitmap bitmap=picture.ToBitmap();
			int count=0;
			for(int y=rectangle.Top;y<rectangle.Bottom;y++) {
				for(int x=rectangle.Left;x<rectangle.Right;x++) {
					count+=bitmap.GetPixel(x,y).ToArgb()==Color.FromArgb(255,colorBackground).ToArgb() ? 0 : 1;
				}
			}
			return count;
		}

		///<summary>"Nothing may cover a tooth in the normal view": the buttons stand there only where nothing ever is, in the big window; at the chart's usual proportions, at any size, they do not.</summary>
		[TestMethod]
		public void Buttons_InTheNormalView_OnlyWhereNothingEverIs() {
			StaRunner.Run(() => {
				foreach(Tuple<Size,float,bool> row in new[] { Tuple.Create(new Size(410,307),1f,false),Tuple.Create(new Size(615,460),1.5f,false),Tuple.Create(new Size(820,614),1f,false),Tuple.Create(new Size(1640,1228),1f,false),
					Tuple.Create(new Size(926,858),1f,true),Tuple.Create(new Size(1389,1287),1.5f,true),Tuple.Create(new Size(926,858),1.5f,false),Tuple.Create(new Size(700,858),1f,true),Tuple.Create(new Size(1900,980),1f,true),Tuple.Create(new Size(1900,960),1.5f,true),Tuple.Create(new Size(3026,1545),1f,true),Tuple.Create(new Size(1300,900),1f,false) })
				{
					using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(row.Item1);
					int Scale(int pixels) => (int)Math.Round(pixels*row.Item2);
					bool isRoom=ToothChartViewPlaces.GetButtons(wrapper.TcData,new Size(Scale(80),Scale(24)),Scale(17),Scale(4),out Rectangle rectangleLeft,out Rectangle rectangleRight);
					Assert.AreEqual(row.Item3,isRoom,row.ToString());
					Assert.IsFalse(rectangleLeft.IntersectsWith(rectangleRight));
					Assert.IsTrue(new Rectangle(Point.Empty,row.Item1).Contains(rectangleLeft) && new Rectangle(Point.Empty,row.Item1).Contains(rectangleRight),row.ToString());
					foreach(Tuple<string,ToothQuickPicture> chart in GetFullCharts(wrapper)) {
						if(isRoom || chart.Item1=="teeth" || chart.Item1=="implants" || chart.Item1=="extractions") {
							Assert.AreEqual(0,CountCovered(chart.Item2,rectangleLeft,wrapper.ColorBackground)+CountCovered(chart.Item2,rectangleRight,wrapper.ColorBackground),row+" "+chart.Item1);
						}
					}
				}
			});
		}

		[TestMethod]
		public void Words_StandWhereNoWatchIs() {
			StaRunner.Run(() => {
				using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(_size);
				wrapper.ResetTeeth();
				List<Rectangle> listPlaces=new List<Rectangle> { new Rectangle(4,292,120,13),new Rectangle(270,292,120,13),new Rectangle(145,2,120,13) };
				Assert.AreEqual(listPlaces[0],ToothChartViewPlaces.GetFree(ToothSceneBuilder.Build(wrapper.TcData),listPlaces,new Rectangle[0]));
				Assert.AreEqual(listPlaces[1],ToothChartViewPlaces.GetFree(ToothSceneBuilder.Build(wrapper.TcData),listPlaces,new[] { listPlaces[0] }));
				wrapper.SetWatch("31",Color.Red);
				Assert.AreEqual(listPlaces[1],ToothChartViewPlaces.GetFree(ToothSceneBuilder.Build(wrapper.TcData),listPlaces,new Rectangle[0]));
				wrapper.SetWatch("18",Color.Red);
				Assert.AreEqual(listPlaces[2],ToothChartViewPlaces.GetFree(ToothSceneBuilder.Build(wrapper.TcData),listPlaces,new Rectangle[0]));
				wrapper.SetWatch("8",Color.Red);
				Assert.AreEqual(listPlaces[0],ToothChartViewPlaces.GetFree(ToothSceneBuilder.Build(wrapper.TcData),listPlaces,new Rectangle[0]),"Nowhere is free: where it usually is");
				Assert.AreEqual(listPlaces[1],ToothChartViewPlaces.GetFree(ToothSceneBuilder.Build(wrapper.TcData),listPlaces,new[] { listPlaces[0] }),"But never on a button");
			});
		}

		///<summary>While the view is changed the buttons are there at every size. A watch on an upper back tooth stands where they usually are: then they are at the foot.</summary>
		[TestMethod]
		public void Buttons_LeaveAWatchInSight() {
			StaRunner.Run(() => {
				using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(_size);
				Rectangle GetLeft(out Rectangle rectangleRight) {
					ToothChartViewPlaces.GetButtons(wrapper.TcData,new Size(80,24),17,4,out Rectangle rectangleLeft,out rectangleRight);
					return rectangleLeft;
				}
				wrapper.ResetTeeth();
				wrapper.SetWatch("31",Color.Red);
				Assert.AreEqual(new Rectangle(0,0,80,17),GetLeft(out Rectangle rectangleHead));
				Assert.AreEqual(new Rectangle(330,0,80,17),rectangleHead);
				wrapper.ResetTeeth();
				wrapper.SetWatch("15",Color.Red);
				Assert.AreEqual(new Rectangle(0,290,80,17),GetLeft(out Rectangle rectangleFoot));
				Assert.AreEqual(new Rectangle(313,290,80,17),rectangleFoot,"Beside the grip for the chart's size");
				wrapper.SetWatch("31",Color.Red);
				Assert.AreEqual(0,GetLeft(out _).Y,"Watches everywhere: where they usually are");
			});
		}
		#endregion Places

		#region Mouse
		private sealed class ChartOnScreen:IDisposable {
			public readonly Form Form;
			public readonly ToothChartWrapper Wrapper;
			public readonly ToothChartRelay Relay;
			public int CountSelectionsChanged;
			public int CountRightClicks;

			public ChartOnScreen(bool isViewChangeable=true) {
				Form=WpfCharts.CreateOffscreenForm(_size);
				Wrapper=WpfCharts.CreateWrapper(_size);
				Wrapper.WpfDrawInSoftware=true;
				Wrapper.IsViewChangeable=isViewChangeable;
				Form.Controls.Add(Wrapper);
				Form.Show();
				Relay=WpfCharts.CreateRelay(Wrapper);
				ChartScenes.Prepare(Relay,ChartScenes.Get("restored-adult"),ChartColorSet.Module);
				Wrapper.ToothSelectionsChanged+=sender => CountSelectionsChanged++;
				Wrapper.RightClicked+=(sender,e) => CountRightClicks++;
				Application.DoEvents();
			}

			public void Mouse(string method,MouseButtons mouseButtons,int x,int y,int clicks=1) {
				typeof(ToothChartImageHost).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(Wrapper.ImageHostWpf,new object[] { new MouseEventArgs(mouseButtons,clicks,x,y,0) });
			}

			public void Wheel(int x,int y,int notches) {
				typeof(ToothChartImageHost).GetMethod("OnMouseWheel",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(Wrapper.ImageHostWpf,
					new object[] { new HandledMouseEventArgs(MouseButtons.None,0,x,y,notches*SystemInformation.MouseWheelScrollDelta) });
			}

			public void DragRight(int x1,int y1,int x2,int y2) {
				Mouse("OnMouseDown",MouseButtons.Right,x1,y1);
				Mouse("OnMouseMove",MouseButtons.Right,(x1+x2)/2,(y1+y2)/2);
				Mouse("OnMouseMove",MouseButtons.Right,x2,y2);
				Mouse("OnMouseUp",MouseButtons.Right,x2,y2);
			}

			public void Click(int x,int y,int clicks=1) {
				Mouse("OnMouseMove",MouseButtons.None,x,y);
				Mouse("OnMouseDown",MouseButtons.Left,x,y,clicks);
				Mouse("OnMouseUp",MouseButtons.Left,x,y,clicks);
			}

			public void Dispose() {
				Form.Dispose();
			}
		}

		[TestMethod]
		public void RightDrag_TurnsTheTeeth_ChoosesNone_AndLeavesWhatIsPrinted() {
			StaRunner.Run(() => {
				using ChartOnScreen chart=new ChartOnScreen();
				string selectedBefore=string.Join(",",chart.Wrapper.SelectedTeeth);
				string describeBefore=ToothSceneBuilder.Build(chart.Wrapper.TcData).Describe();
				int countChanged=0;
				chart.Wrapper.ViewChanged+=(sender,e) => countChanged++;
				chart.DragRight(200,80,260,20);
				Assert.IsTrue(chart.Wrapper.View.Tilt>15 && chart.Wrapper.View.Turn>15,chart.Wrapper.View.Tilt+", "+chart.Wrapper.View.Turn);
				Assert.AreEqual(3,countChanged,"Twice while the hand moved, once when it was done");
				Assert.AreEqual(ToothSceneBuilder.Build(chart.Wrapper.TcData,chart.Wrapper.View).Describe(),chart.Wrapper.ImageHostWpf.SceneShown.Describe(),"It is on the screen at once.");
				Assert.AreEqual(selectedBefore,string.Join(",",chart.Wrapper.SelectedTeeth));
				Assert.AreEqual(0,chart.CountSelectionsChanged);
				Assert.AreEqual(0,chart.CountRightClicks);
				Assert.AreEqual(describeBefore,ToothSceneBuilder.Build(chart.Wrapper.TcData).Describe());
				using(Bitmap bitmap=chart.Relay.GetBitmap()) {
					chart.Wrapper.ResetView();
					using Bitmap bitmapNormal=chart.Relay.GetBitmap();
					CollectionAssert.AreEqual(ChartImageCompare.GetPixelsArgb(bitmapNormal),ChartImageCompare.GetPixelsArgb(bitmap),"A picture that leaves the screen is always the normal view.");
				}
				Assert.IsFalse(chart.Wrapper.View.IsChanged);
				Assert.AreEqual(describeBefore,chart.Wrapper.ImageHostWpf.SceneShown.Describe());
			});
		}

		[TestMethod]
		public void RightClick_AsksForTheMenu_AndNothingElse() {
			StaRunner.Run(() => {
				using ChartOnScreen chart=new ChartOnScreen();
				chart.Mouse("OnMouseDown",MouseButtons.Right,200,80);
				chart.Mouse("OnMouseMove",MouseButtons.Right,201,81);
				chart.Mouse("OnMouseUp",MouseButtons.Right,201,81);
				Assert.AreEqual(1,chart.CountRightClicks);
				Assert.AreEqual(0,chart.CountSelectionsChanged);
				Assert.IsFalse(chart.Wrapper.View.IsChanged);
				chart.Click(200,80);
				Assert.AreEqual(1,chart.CountSelectionsChanged,"The left button chooses teeth as before.");
			});
		}

		[TestMethod]
		public void Click_OnATurnedChart_ChoosesTheToothThatIsSeen() {
			StaRunner.Run(() => {
				using ChartOnScreen chart=new ChartOnScreen();
				chart.DragRight(200,80,290,40);
				ToothQuickPicture picture=ToothQuickRenderer.Render(chart.Wrapper.ImageHostWpf.SceneShown);
				int countOther=0;
				for(int x=5;x<_size.Width;x+=9) {
					for(int y=20;y<_size.Height;y+=17) {
						string toothSeen=picture.GetToothAt(new Point(x,y));
						if(toothSeen=="" || !chart.Wrapper.TcData.IsNumberShown(toothSeen)) {
							continue;
						}
						foreach(string toothId in chart.Wrapper.SelectedTeeth.ToArray()) {
							chart.Wrapper.SetSelected(toothId,false);
						}
						chart.Click(x,y);
						CollectionAssert.AreEqual(new[] { toothSeen },chart.Wrapper.SelectedTeeth.ToArray(),"At "+x+","+y);
						countOther+=chart.Wrapper.TcData.GetToothAtPoint(new Point(x,y))==toothSeen ? 0 : 1;
					}
				}
				Assert.IsTrue(countOther>0,"Somewhere the tooth that is seen is not the one whose place is nearest, or this test shows nothing.");
			});
		}

		[TestMethod]
		public void DoubleClick_WhereNoToothIs_BringsTheNormalViewBack_AndLeavesTheSelection() {
			StaRunner.Run(() => {
				using ChartOnScreen chart=new ChartOnScreen();
				chart.DragRight(200,80,200,20);
				ToothQuickPicture picture=ToothQuickRenderer.Render(chart.Wrapper.ImageHostWpf.SceneShown);
				Point pointEmpty=Enumerable.Range(0,_size.Width).Select(x => new Point(x,2)).First(picture.IsBackgroundAt);
				Point pointTooth=Enumerable.Range(0,_size.Width).Select(x => new Point(x,70)).First(x => picture.GetToothAt(x)!="");
				string selectedBefore=string.Join(",",chart.Wrapper.SelectedTeeth.OrderBy(x => x));
				chart.Click(pointTooth.X,pointTooth.Y);
				chart.Click(pointTooth.X,pointTooth.Y,clicks:2);
				Assert.IsTrue(chart.Wrapper.View.IsChanged,"On a tooth, two clicks are two clicks.");
				chart.Click(pointEmpty.X,pointEmpty.Y);
				Assert.IsTrue(chart.Wrapper.View.IsChanged);
				chart.Click(pointEmpty.X,pointEmpty.Y,clicks:2);
				Assert.IsFalse(chart.Wrapper.View.IsChanged);
				Assert.AreEqual(selectedBefore,string.Join(",",chart.Wrapper.SelectedTeeth.OrderBy(x => x)));
			});
		}

		[TestMethod]
		public void Wheel_Zooms_HeldItMoves_AndClicksFindTheirTeeth() {
			StaRunner.Run(() => {
				using ChartOnScreen chart=new ChartOnScreen();
				chart.Mouse("OnMouseDown",MouseButtons.Middle,200,80);
				chart.Mouse("OnMouseMove",MouseButtons.Middle,150,80);
				chart.Mouse("OnMouseUp",MouseButtons.Middle,150,80);
				Assert.IsFalse(chart.Wrapper.View.IsChanged,"There is nothing to move in the normal view.");
				Assert.AreEqual(0,chart.CountSelectionsChanged);
				chart.Wheel(200,100,4);
				Assert.IsTrue(chart.Wrapper.View.Zoom>2);
				Assert.AreEqual(ToothSceneBuilder.Build(chart.Wrapper.TcData,chart.Wrapper.View).Describe(),chart.Wrapper.ImageHostWpf.SceneShown.Describe(),"On the screen at once");
				Rectangle rectangleBefore=chart.Wrapper.View.GetPart(_size);
				chart.Mouse("OnMouseDown",MouseButtons.Middle,200,80);
				chart.Mouse("OnMouseMove",MouseButtons.Middle,150,80);
				chart.Mouse("OnMouseUp",MouseButtons.Middle,150,80);
				Assert.AreEqual(rectangleBefore.X+50,chart.Wrapper.View.GetPart(_size).X,1);
				Assert.AreEqual(0,chart.CountSelectionsChanged);
				int countNumbers=0;
				foreach(ToothSceneItem2D item in chart.Wrapper.ImageHostWpf.SceneShown.Items2D.Where(x => x.Source.StartsWith("number ")).ToList()) {
					Point point=new Point(item.Origin.X+item.WidthPixels/2,item.Origin.Y+item.Font.Height/2);
					if(!new Rectangle(0,0,_size.Width,_size.Height).Contains(point)) {
						continue;
					}
					foreach(string toothId in chart.Wrapper.SelectedTeeth.ToArray()) {
						chart.Wrapper.SetSelected(toothId,false);
					}
					chart.Click(point.X,point.Y);
					CollectionAssert.AreEqual(new[] { item.Source.Substring("number ".Length) },chart.Wrapper.SelectedTeeth.ToArray());
					countNumbers++;
				}
				Assert.IsTrue(countNumbers>=6,countNumbers+" numbers were seen.");
				Assert.IsTrue(WpfRendererTests.PumpUntil(() => !chart.Wrapper.ImageHostWpf.IsViewMovingForTests,5000),"The wheel rests.");
				chart.Relay.CursorTool=CursorTool.Pen;
				chart.Wheel(200,100,4);
				Assert.IsFalse(chart.Wrapper.View.IsChanged);
			});
		}

		[TestMethod]
		public void TongueSide_KeepsTheAngles_AndEndsWithTheNormalView() {
			StaRunner.Run(() => {
				using ChartOnScreen chart=new ChartOnScreen();
				chart.DragRight(200,80,200,20);
				float tilt=chart.Wrapper.View.Tilt;
				chart.Wrapper.SetTongueSide(true);
				Assert.AreEqual(tilt,chart.Wrapper.View.Tilt);
				Assert.IsTrue(chart.Wrapper.ImageHostWpf.SceneShown.Items3D.Any(x => x.ToothId.StartsWith(ToothGraphic.PREFIX_TONGUE_SIDE)),"On the screen at once");
				Assert.IsFalse(ToothSceneBuilder.Build(chart.Wrapper.TcData).Items3D.Any(x => x.ToothId.StartsWith(ToothGraphic.PREFIX_TONGUE_SIDE)));
				chart.Wrapper.SetTongueSide(false);
				Assert.AreEqual(tilt,chart.Wrapper.View.Tilt);
				chart.Wrapper.SetTongueSide(true);
				chart.Wrapper.ResetView();
				Assert.IsFalse(chart.Wrapper.View.IsTongueSide);
				chart.Relay.CursorTool=CursorTool.Pen;
				chart.Wrapper.SetTongueSide(true);
				Assert.IsFalse(chart.Wrapper.View.IsChanged);
				chart.Relay.CursorTool=CursorTool.Pointer;
				chart.Wrapper.SetTongueSide(true);
				chart.Wrapper.Engine=ToothChartEngine.Simple2D;
				Assert.IsFalse(chart.Wrapper.IsViewAvailable || chart.Wrapper.View.IsChanged,"The simple 2D chart has no view to change.");
			});
		}

		[TestMethod]
		public void ADrawingTool_NeedsTheNormalView() {
			StaRunner.Run(() => {
				using ChartOnScreen chart=new ChartOnScreen();
				chart.DragRight(200,80,200,20);
				Assert.IsTrue(chart.Wrapper.View.IsChanged);
				chart.Relay.CursorTool=CursorTool.Pen;
				Assert.IsFalse(chart.Wrapper.View.IsChanged);
				chart.DragRight(200,80,200,20);
				Assert.IsFalse(chart.Wrapper.View.IsChanged);
				Assert.AreEqual(0,chart.Wrapper.TcData.PointList.Count,"And the right button draws nothing.");
			});
		}

		///<summary>Charts that no one gave a bar (sheets, File > Graphics, the perio chart): as they were.</summary>
		[TestMethod]
		public void AChartWhoseViewIsFixed_KeepsItsMouse() {
			StaRunner.Run(() => {
				using ChartOnScreen chart=new ChartOnScreen(isViewChangeable:false);
				Assert.IsFalse(chart.Wrapper.IsViewAvailable);
				chart.Mouse("OnMouseMove",MouseButtons.None,200,80);
				chart.Mouse("OnMouseDown",MouseButtons.Right,200,80);
				chart.Mouse("OnMouseUp",MouseButtons.Right,200,80);
				Assert.AreEqual(1,chart.CountSelectionsChanged);
				Assert.AreEqual(0,chart.CountRightClicks);
				Assert.IsFalse(chart.Wrapper.View.IsChanged);
			});
		}
		#endregion Mouse
	}
}

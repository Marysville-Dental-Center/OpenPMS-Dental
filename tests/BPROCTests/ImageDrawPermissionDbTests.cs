// The owner's rule of 2026-12-22 (docs/decisions/owner-questions.md): drawing on an image needs Image Edit, and Signed Image Edit on a signed image,
// in every way a drawing is added, changed or deleted. The Imaging module's display, built in memory and never shown, on a scratch database;
// images are stored in the database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ImageDrawPermissionDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private Patient _patient=new Patient();
		private Userod? _userodBefore;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodBefore=Security.CurUser;
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
			_patient=PatientT.CreatePatient(suffix:"Draw",lName:"Sample",fName:"Jane");
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodBefore;
			PrefT.RevertPrefChanges();
		}

		private static void LogInWith(params EnumPermType[] arrayPermTypes) {
			long userGroupNum=UserGroupT.CreateUserGroup("Draw test group "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in arrayPermTypes) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
		}

		///<summary>An image with a line from 20,20 to 60,20, a text at 20,60 and a scale.</summary>
		private Document NewImage(bool isSigned) {
			using Bitmap bitmap=new Bitmap(100,100);
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			Document document=ImageStore.Import(memoryStream.ToArray(),Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,ImageType.Photo,_patient,"image/png",".png");
			if(isSigned) {
				Document documentOld=document.Copy();
				document.Signature="synthetic-signature";
				Documents.Update(document,documentOld);
			}
			ImageDraw imageDrawLine=new ImageDraw { DocNum=document.DocNum,DrawType=ImageDrawType.Line,ColorDraw=Color.Red,DrawText="" };
			imageDrawLine.SetDrawingSegment(new List<PointF> { new PointF(20,20),new PointF(60,20) });
			ImageDraws.Insert(imageDrawLine);
			ImageDraw imageDrawText=new ImageDraw { DocNum=document.DocNum,DrawType=ImageDrawType.Text,ColorDraw=Color.Red,ColorBack=Color.White,FontSize=20 };
			imageDrawText.SetLocAndText(new Point(20,60),"Words");
			ImageDraws.Insert(imageDrawText);
			ImageDraws.Insert(new ImageDraw { DocNum=document.DocNum,DrawType=ImageDrawType.ScaleValue,DrawingSegment="10 1 mm",DrawText="" });
			return Documents.GetByNum(document.DocNum);
		}

		private static string Drawings(long docNum) {
			return string.Join(";",ImageDraws.RefreshForDoc(docNum).OrderBy(x => x.ImageDrawNum).Select(x => x.ImageDrawNum+" "+x.DrawType+" "+x.DrawingSegment+" "+x.DrawText+" "
				+x.ColorDraw.ToArgb()));
		}

		///<summary>In each drawing mode: a press on the line, a drag and a release, then the same on empty image, then a double click on the text. Returns
		///the messages shown.</summary>
		private List<string> DrawEverywhere(Document document) {
			return WindowRig.Run(() => {
				using Form form=new Form { Size=new Size(400,400) };
				ControlImageDisplay controlImageDisplay=new ControlImageDisplay { PatientCur=_patient,ColorFore=Color.Blue,ColorTextBack=Color.Yellow,Size=new Size(300,300) };
				form.Controls.Add(controlImageDisplay);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				controlImageDisplay.CreateControl();
				controlImageDisplay.SetDocumentShowing(0,document);
				SelectDocument(controlImageDisplay,document.DocNum);
				controlImageDisplay.ZoomSliderValue=100;
				controlImageDisplay.SetCropPanAdj(EnumCropPanAdj.Pan);//as the Draw button does; in Crop, the crop's own check would answer first
				Assert.IsTrue(controlImageDisplay.IsBitmapShowing(),"The picture is shown.");
				foreach(EnumDrawMode enumDrawMode in new[] { EnumDrawMode.Pen,EnumDrawMode.Polygon,EnumDrawMode.LineEditPoints,EnumDrawMode.Line,EnumDrawMode.ChangeColor,
					EnumDrawMode.Text,EnumDrawMode.LineMeasure,EnumDrawMode.LineSetScale,EnumDrawMode.Eraser })
				{
					controlImageDisplay.SetDrawMode(enumDrawMode);
					Press(controlImageDisplay,new PointF(20,20),new PointF(30,40));
					Press(controlImageDisplay,new PointF(80,80),new PointF(90,95));
				}
				controlImageDisplay.SetDrawMode(EnumDrawMode.Text);
				Mouse(controlImageDisplay,"panelMain_MouseDown",new PointF(25,65));
				Mouse(controlImageDisplay,"panelMain_MouseMove",new PointF(45,75));
				Mouse(controlImageDisplay,"panelMain_MouseUp",new PointF(45,75));
				Mouse(controlImageDisplay,"panelMain_MouseDoubleClick",new PointF(45,75));
			});
		}

		///<summary>SelectTreeNode2 of the document. By reflection: its argument's type is in WpfControlsOD, which this project does not reference.</summary>
		private static void SelectDocument(ControlImageDisplay controlImageDisplay,long docNum) {
			MethodInfo methodInfo=typeof(ControlImageDisplay).GetMethod("SelectTreeNode2",FLAGS)!;
			Type typeNode=methodInfo.GetParameters()[0].ParameterType;
			object nodeType=Enum.Parse(typeNode.GetField("NodeType")!.FieldType,"Document");
			methodInfo.Invoke(controlImageDisplay,new object?[] { Activator.CreateInstance(typeNode,nodeType,docNum),"" });
		}

		private static void Press(ControlImageDisplay controlImageDisplay,PointF pointFrom,PointF pointTo) {
			Mouse(controlImageDisplay,"panelMain_MouseDown",pointFrom);
			Mouse(controlImageDisplay,"panelMain_MouseMove",pointTo);
			Mouse(controlImageDisplay,"panelMain_MouseUp",pointTo);
		}

		///<summary>At a point of the image: the point of the panel that the display itself reads as that point, found by its own conversion.</summary>
		private static void Mouse(ControlImageDisplay controlImageDisplay,string method,PointF pointImage) {
			MethodInfo methodInfoConvert=typeof(ControlImageDisplay).GetMethod("ControlPointToBitmapPointF",FLAGS)!;
			PointF Convert(int x,int y) {
				return (PointF)methodInfoConvert.Invoke(controlImageDisplay,new object[] { new Point(x,y) })!;
			}
			PointF point0=Convert(0,0);
			PointF point1=Convert(100,100);
			Point pointPanel=new Point((int)Math.Round((pointImage.X-point0.X)*100/(point1.X-point0.X)),(int)Math.Round((pointImage.Y-point0.Y)*100/(point1.Y-point0.Y)));
			typeof(ControlImageDisplay).GetMethod(method,FLAGS)!.Invoke(controlImageDisplay,new object?[] { null,new MouseEventArgs(MouseButtons.Left,1,pointPanel.X,pointPanel.Y,0) });
		}

		[TestMethod]
		public void WithoutImageEdit_NoToolChangesAnything() {
			Document document=NewImage(isSigned:false);
			string drawings=Drawings(document.DocNum);
			LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageCreate);
			List<string> listMessages=DrawEverywhere(document);
			Assert.AreEqual(drawings,Drawings(document.DocNum));
			Assert.IsTrue(listMessages.Count>0 && listMessages.All(x => x.Contains("Not authorized") || x.Contains("Image Edit")),string.Join(" | ",listMessages));
		}

		[TestMethod]
		public void OnASignedImage_ImageEditIsNotEnough() {
			Document document=NewImage(isSigned:true);
			string drawings=Drawings(document.DocNum);
			LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageEdit);
			DrawEverywhere(document);
			Assert.AreEqual(drawings,Drawings(document.DocNum));
		}

		[TestMethod]
		public void WithThePermissions_TheToolsWork_AlsoOnASignedImage() {
			foreach(bool isSigned in new[] { false,true }) {
				Document document=NewImage(isSigned);
				string drawings=Drawings(document.DocNum);
				LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageEdit,EnumPermType.SignedImageEdit);
				DrawEverywhere(document);
				Assert.AreNotEqual(drawings,Drawings(document.DocNum),"So the tests above drew for real.");
				Assert.IsTrue(ImageDraws.RefreshForDoc(document.DocNum).Any(x => x.DrawType==ImageDrawType.Pen));
			}
		}
	}
}

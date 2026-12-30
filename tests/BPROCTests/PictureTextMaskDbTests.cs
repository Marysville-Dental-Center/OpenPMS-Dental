// PII-MASK (docs/specs/private-fields-on-screens.md, section 2c): the texts of a mount and those written onto an image or a mount hide birth dates and Social Security numbers on the screen from a user without
// the right. What is stored, exported, copied, printed and sent stays whole, and an edit window never saves a mask. Pictures are compared point by point. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class PictureTextMaskDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const string TEXT="[NameLF]\r\n[Birthdate] [SSN]\r\nborn 3/17/1984, 000-45-1234\r\ntaken 12/01/2026";
		private const string TEXT_MASKED="[NameLF]\r\nx/xx/xxxx xxx-xx-1234\r\nborn x/xx/xxxx, xxx-xx-1234\r\ntaken 12/01/2026";
		private const string DRAWN="Mar 17, 1984; #14";
		private const string DRAWN_MASKED="xxx xx, xxxx; #14";
		private readonly List<IDisposable> _listUsers=new List<IDisposable>();
		private Patient _patient=null!;
		private Mount _mount=null!;
		private MountItem _mountItem=null!;
		private ImageDraw _imageDraw=null!;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
			Patient patient=PatientT.CreatePatient(lName:"Sample",fName:"Jane",birthDate:new DateTime(1984,3,17));
			Patient patientOld=patient.Copy();
			patient.SSN="000451234";
			Patients.Update(patient,patientOld);
			_patient=Patients.GetPat(patient.PatNum);
			_mount=new Mount { PatNum=_patient.PatNum,DocCategory=Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,DateCreated=DateTime.Now,Description="Series",Note="",Width=320,Height=200,ColorBack=Color.Black,
				ColorFore=Color.White,ColorTextBack=Color.Black };
			_mount.MountNum=Mounts.Insert(_mount);
			MountItems.Insert(new MountItem { MountNum=_mount.MountNum,ItemOrder=0,Xpos=10,Ypos=10,Width=300,Height=120,ToothNumbers="",TextShowing=TEXT,FontSize=10 });
			_mountItem=MountItems.GetItemsForMount(_mount.MountNum).Single();
			_imageDraw=new ImageDraw { MountNum=_mount.MountNum,DrawType=ImageDrawType.Text,ColorDraw=Color.Red,ColorBack=Color.White,FontSize=10 };
			_imageDraw.SetLocAndText(new Point(20,150),DRAWN);
			_imageDraw.ImageDrawNum=ImageDraws.Insert(_imageDraw);
		}

		[TestCleanup]
		public void TestCleanup() {
			_listUsers.AsEnumerable().Reverse().ToList().ForEach(x => x.Dispose());
			PrefT.RevertPrefChanges();
		}

		private void SignIn(params EnumPermType[] arrayPermTypes) {
			_listUsers.Add(new TestUser(arrayPermTypes.Concat(new[] { EnumPermType.ImagingModule,EnumPermType.ImageEdit,EnumPermType.ImageCreate }).ToArray()));
		}

		private void SignInWithBothRights() => SignIn(EnumPermType.PatientDOBView,EnumPermType.PatientSSNView);

		private void StoreTexts(string text,string drawn) {
			DataCore.NonQ("UPDATE mountitem SET TextShowing='"+POut.String(text)+"' WHERE MountNum="+POut.Long(_mount.MountNum));
			_imageDraw.SetLocAndText(new Point(20,150),drawn);
			DataCore.NonQ("UPDATE imagedraw SET DrawText='"+POut.String(_imageDraw.DrawText)+"' WHERE ImageDrawNum="+POut.Long(_imageDraw.ImageDrawNum));
		}

		private string GetStored() {
			return MountItems.GetItemsForMount(_mount.MountNum).Single().TextShowing+" | "+ImageDraws.RefreshForMount(_mount.MountNum).Single().GetTextString();
		}

		private static string GetPixels(Bitmap? bitmap) {
			using Bitmap bitmapOf=bitmap!;
			return string.Join(" ",Enumerable.Range(0,bitmapOf.Width*bitmapOf.Height).Select(x => bitmapOf.GetPixel(x%bitmapOf.Width,x/bitmapOf.Width).ToArgb().ToString("x")));
		}

		#region The texts
		[TestMethod]
		public void EachRight_ShowsItsOwn() {
			PictureTextMask pictureTextMask=new PictureTextMask(_patient,isBirthdateHidden:true,isSsnHidden:true);
			Assert.AreEqual(TEXT_MASKED,pictureTextMask.GetShownWithFields(TEXT));
			Assert.AreEqual(TEXT_MASKED.Split("\r\n")[2],pictureTextMask.GetShown(TEXT).Split("\r\n")[2]);
			StringAssert.Contains(pictureTextMask.GetShown(TEXT),"[Birthdate] [SSN]","A text that is edited keeps its fields.");
			foreach(string text in new[] { "Upper left, tooth 14","12/01/2026","0004599990","3.2 mm; mesial","" }) {
				Assert.AreEqual(text,pictureTextMask.GetShownWithFields(text));
			}
			foreach(string text in new[] { "DOB: 5/6/1990","SSN 000459999","000-45-9999" }) {//of somebody else: by the word before it, or its look
				Assert.AreNotEqual(text,pictureTextMask.GetShown(text));
			}
			string shown=new PictureTextMask(_patient,isBirthdateHidden:false,isSsnHidden:true).GetShownWithFields(TEXT);
			Assert.IsTrue(shown.Contains("[Birthdate] xxx-xx-1234") && shown.Contains("born 3/17/1984, xxx-xx-1234"),shown);
			shown=new PictureTextMask(_patient,isBirthdateHidden:true,isSsnHidden:false).GetShownWithFields(TEXT);
			Assert.IsTrue(shown.Contains("x/xx/xxxx [SSN]") && shown.Contains("born x/xx/xxxx, 000-45-1234"),shown);
			Assert.AreSame(TEXT,new PictureTextMask(_patient,isBirthdateHidden:false,isSsnHidden:false).GetShownWithFields(TEXT));
		}

		///<summary>As the OpenPMS API tells the patient to a user without the rights: without the values. Then by shape, and what is no full date and no number stays.</summary>
		[TestMethod]
		public void WithoutTheValues_FullDatesAndNumbersAreHiddenByShape_AndAllElseStays() {
			Patient patient=_patient.Copy();
			patient.Birthdate=DateTime.MinValue;
			typeof(TableBase).GetMethod("SetColumnsNotKnown",FLAGS)!.Invoke(patient,new object[] { new[] { nameof(Patient.Birthdate) } });
			foreach(PictureTextMask pictureTextMask in new[] { new PictureTextMask(patient,isBirthdateHidden:true,isSsnHidden:true),new PictureTextMask(null,isBirthdateHidden:true,isSsnHidden:true) }) {
				Assert.AreEqual("DOB xx/xx/xxxx, #14, 12.5 mm",pictureTextMask.GetShown("DOB 03/17/1984, #14, 12.5 mm"));
				foreach((string text,string shown) in new[] { ("3/17/1984","x/xx/xxxx"),("3/17/84","x/xx/xx"),("17.03.1984","xx.xx.xxxx"),("84-03-17","xx-xx-xx"),("1984-03-17 09:15","xxxx-xx-xx 09:15"),("19840317","xxxxxxxx"),
					("03171984","xxxxxxxx"),("031784","xxxxxx"),("3 17 1984","x xx xxxx"),("Mar 17, 1984","xxx xx, xxxx"),("March 17th 1984","xxxxx xxxx xxxx"),("17 March 1984","xx xxxxx xxxx"),("17-Mar-84","xx-xxx-xx"),
					("17Mar1984","xxxxxxxxx"),("1984 Mar 17","xxxx xxx xx"),("Sept. 5, 2012","xxxx. x, xxxx"),("taken 12/01/2026 by JD","taken xx/xx/xxxx by JD"),
					("000-45-1234","xxx-xx-1234"),("000 45 1234","xxx xx 1234"),("000451234","xxxxx1234"),("SSN 1234","SSN xxxx"),("SSN 000-45-1234","SSN xxx-xx-1234"),("SS# 1234","SS# xxxx"),("ssn: ***-**-1234","ssn: ***-**-xxxx") })
				{
					Assert.AreEqual(shown,pictureTextMask.GetShown(text),text);
				}
				foreach(string text in new[] { "#14","14, 19, 30","#3-14","3 14 19","12.5 mm","14 mm x 9.5 mm","May 5, 14 mm","1984","in 1984","03/1984","Mar 1984","9:15","09:15:30","70 kV, 7 mA, 0.12 s","70kV 0.080s 1024x1536","1:1","2/3","100%",
					"13/45/1984","99.99.99","Plan 2026: #8, #9","206-555-0101","ISO 12345","3.2 mm; mesial","Exposure 160 ms","0.123456","Line 1\r\n#5" })
				{
					Assert.AreEqual(text,pictureTextMask.GetShown(text),text);
				}
			}
			Assert.AreEqual("3/17/1984 xxx-xx-1234",new PictureTextMask(null,isBirthdateHidden:false,isSsnHidden:true).GetShown("3/17/1984 000-45-1234"));
			Assert.AreEqual("x/xx/xxxx 000-45-1234",new PictureTextMask(null,isBirthdateHidden:true,isSsnHidden:false).GetShown("3/17/1984 000-45-1234"));
			//While the practice masks the values on its screens, the API tells them to nobody: a field has its mask for whoever has the right too, and a typed text stays.
			PictureTextMask pictureTextMaskAllowed=new PictureTextMask(patient,isBirthdateHidden:false,isSsnHidden:false);
			Assert.AreEqual("xx/xx/xxxx, 3/17/1984 [SSN]",pictureTextMaskAllowed.GetShownWithFields("[Birthdate], 3/17/1984 [SSN]"));
			Assert.IsTrue(PictureTextMask.IsValueMissing("born [birthdate]",patient));
			Assert.IsFalse(PictureTextMask.IsValueMissing("[NameLF] [SSN]",patient) || PictureTextMask.IsValueMissing("[Birthdate] [SSN]",_patient));
			//With the values another date stays, as EachRight_ShowsItsOwn has it.
			Assert.AreEqual("DOB xx/xx/xxxx, #14, 12/01/2026",new PictureTextMask(_patient,isBirthdateHidden:true,isSsnHidden:true).GetShown("DOB 03/17/1984, #14, 12/01/2026"));
			Assert.AreEqual("[NameLF] xx/xx/xxxx xxx-xx-xxxx",new PictureTextMask(null,isBirthdateHidden:true,isSsnHidden:true).GetShownWithFields("[NameLF] [Birthdate] [SSN]"));
		}
		#endregion The texts

		#region Pictures
		///<summary>Of the mount: for the screen as if the masks stood in it, for everything else whole; and of nothing that is stored.</summary>
		[TestMethod]
		public void ThePictureOfAMount_HidesThemOnTheScreenAlone() {
			SignInWithBothRights();
			string whole=GetPixels(MountHelper.GetBitmapOfMountFromDb(_mount.MountNum));
			Assert.AreEqual(whole,GetPixels(MountHelper.GetBitmapOfMountFromDb(_mount.MountNum,null,isForScreen:true)),"Who may see them sees them.");
			StoreTexts(TEXT_MASKED,DRAWN_MASKED);
			string masked=GetPixels(MountHelper.GetBitmapOfMountFromDb(_mount.MountNum));
			Assert.AreNotEqual(whole,masked);
			StoreTexts(TEXT,DRAWN);
			SignIn();
			Assert.IsTrue(masked==GetPixels(MountHelper.GetBitmapOfMountFromDb(_mount.MountNum,null,isForScreen:true)),"On the screen.");
			Assert.IsTrue(whole==GetPixels(MountHelper.GetBitmapOfMountFromDb(_mount.MountNum)),"What is sent or printed.");
			Assert.AreEqual(TEXT+" | "+DRAWN,GetStored());
		}

		private List<string> OnDisplay(string picture="",float scale=1) {
			List<string> listPixels=new List<string>();
			List<string> listMessages=WindowRig.Run(() => {
				using Form form=new Form { Size=new Size(500,400) };
				ControlImageDisplay controlImageDisplay=new ControlImageDisplay { PatientCur=_patient,Size=new Size(400,300) };
				form.Controls.Add(controlImageDisplay);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				controlImageDisplay.CreateControl();
				controlImageDisplay.LayoutManager.SetScaleMS(scale);
				controlImageDisplay.SetShowDrawings(true,true,new List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD>());
				controlImageDisplay.SelectTreeNode2(new NodeTypeAndKey(EnumImageNodeType.Mount,_mount.MountNum));
				WindowRig.WaitForPictures(controlImageDisplay);
				Assert.IsTrue(controlImageDisplay.IsMountShowing());
				controlImageDisplay.ZoomSliderValue=100;
				Control panelMain=WindowRig.Get<Control>(controlImageDisplay,"panelMain");
				Bitmap Draw(Action<Graphics> action) {
					Bitmap bitmap=new Bitmap(panelMain.Width,panelMain.Height);
					using Graphics g=Graphics.FromImage(bitmap);
					action(g);
					return bitmap;
				}
				listPixels.Add(GetPixels(Draw(g => typeof(ControlImageDisplay).GetMethod("panelMain_Paint",FLAGS)!.Invoke(controlImageDisplay,
					new object?[] { null,new PaintEventArgs(g,new Rectangle(Point.Empty,panelMain.Size)) }))));
				if(picture!="") {
					using Bitmap bitmapPanel=Draw(g => typeof(ControlImageDisplay).GetMethod("panelMain_Paint",FLAGS)!.Invoke(controlImageDisplay,new object?[] { null,new PaintEventArgs(g,new Rectangle(Point.Empty,panelMain.Size)) }));
					bitmapPanel.Save(picture,System.Drawing.Imaging.ImageFormat.Png);
				}
				listPixels.Add(GetPixels(Draw(g => {//as Copy and Export draw it
					g.TranslateTransform(panelMain.Width/2,panelMain.Height/2);
					typeof(ControlImageDisplay).GetMethod("DrawMount",FLAGS)!.Invoke(controlImageDisplay,new object[] { g,true });
				})));
				listPixels.Add(GetPixels(Draw(g => controlImageDisplay.printDocument_PrintPage(controlImageDisplay,
					new System.Drawing.Printing.PrintPageEventArgs(g,new Rectangle(0,0,panelMain.Width,panelMain.Height),new Rectangle(0,0,panelMain.Width,panelMain.Height),new System.Drawing.Printing.PageSettings())))));
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			return listPixels;
		}

		[TestMethod]
		public void TheImagesModule_HidesThemOnTheScreen_AndCopiesExportsAndPrintsThemWhole() {
			SignInWithBothRights();
			List<string> listWhole=OnDisplay();
			StoreTexts(TEXT_MASKED,DRAWN_MASKED);
			List<string> listMasked=OnDisplay();
			StoreTexts(TEXT,DRAWN);
			SignIn();
			List<string> listShown=OnDisplay();
			for(int i=0;i<3;i++) {
				Assert.IsTrue(listWhole[i]!=listMasked[i],"The texts are drawn: "+i);
			}
			Assert.IsTrue(listShown[0]==listMasked[0],"The screen has the masks.");
			Assert.IsTrue(listShown[1]==listWhole[1],"A copy is whole.");
			Assert.IsTrue(listShown[2]==listWhole[2],"Paper is whole.");
			Assert.AreEqual(TEXT+" | "+DRAWN,GetStored());
		}

		///<summary>Opt-in: OPMS_PICTURE_TEXTS_GALLERY names the folder. The mount in the Images module as a user without the rights saw it before, and sees it now.</summary>
		[TestMethod]
		public void Gallery() {
			string folder=Environment.GetEnvironmentVariable("OPMS_PICTURE_TEXTS_GALLERY")??"";
			if(folder=="") {
				Assert.Inconclusive("Set OPMS_PICTURE_TEXTS_GALLERY to a folder.");
			}
			System.IO.Directory.CreateDirectory(folder);
			StoreTexts("DOB 03/17/1984, #14, 12.5 mm","#14, 12.5 mm");
			if(Environment.GetEnvironmentVariable("OPMS_PICTURE_TEXTS_BY_SHAPE")=="1") {
				typeof(TableBase).GetMethod("SetColumnsNotKnown",FLAGS)!.Invoke(_patient,new object[] { new[] { nameof(Patient.Birthdate) } });
			}
			foreach(bool isBefore in new[] { true,false }) {
				if(isBefore) {
					SignInWithBothRights();
				}
				else {
					SignIn();
				}
				foreach(int percent in new[] { 100,150 }) {
					OnDisplay(System.IO.Path.Combine(folder,"mount-"+(isBefore ? "before" : "after")+"-"+percent+".png"),percent/100f);
				}
			}
		}
		#endregion Pictures

		#region Edit windows
		private static void Show(Func<FrmODBase> funcMake,Action action) {
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			int countWindows=0;
			List<string> listMessages=WindowRig.Run(() => {
				FrmODBase frmODBase=funcMake();
				frmODBase.Shown+=(sender,e) => {
					try {
						action();
					}
					catch(Exception ex) {//said by the test, not by a window
						exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
						frmODBase.IsDialogCancel=true;
					}
				};
				frmODBase.ShowDialog();
				exceptionDispatchInfo?.Throw();
			},form => countWindows++==0);
			Assert.IsTrue(countWindows<=1,string.Join(" | ",listMessages));
		}

		///<summary>A masked text cannot be typed in, and Save stores what else was changed, never the mask. Who may see everything edits it as before.</summary>
		[TestMethod]
		public void TheEditWindows_NeverSaveAMask() {
			foreach(bool isAllowed in new[] { false,true }) {
				if(isAllowed) {
					SignInWithBothRights();
				}
				else {
					SignIn();
				}
				PictureTextMask textMask=PictureTextMask.ForUser(_patient);
				StoreTexts(TEXT,DRAWN);
				FrmMountItemEdit? frmMountItemEdit=null;
				Show(() => frmMountItemEdit=new FrmMountItemEdit { MountItemCur=MountItems.GetItemsForMount(_mount.MountNum).Single(),TextMask=textMask },() => {
					WpfControls.UI.TextBox textTextShowing=WindowRig.Get<WpfControls.UI.TextBox>(frmMountItemEdit!,"textTextShowing");
					Assert.AreEqual(!isAllowed,textTextShowing.ReadOnly);
					Assert.AreEqual(isAllowed,textTextShowing.Text.Contains("3/17/1984"));
					Assert.AreEqual(isAllowed,textTextShowing.Text.Contains("000-45-1234"));
					StringAssert.Contains(textTextShowing.Text,"[Birthdate] [SSN]");
					if(isAllowed) {
						textTextShowing.Text="Other words";
					}
					WindowRig.Get<WpfControls.UI.TextVInt>(frmMountItemEdit!,"textXpos").Value=33;
					WindowRig.Call(frmMountItemEdit!,"butSave_Click");
				});
				FrmImageDrawEdit? frmImageDrawEdit=null;
				Show(() => frmImageDrawEdit=new FrmImageDrawEdit { ImageDrawCur=ImageDraws.RefreshForMount(_mount.MountNum).Single(),ZoomVal=100,TextMask=textMask },() => {
					WpfControls.UI.TextBox textDrawText=WindowRig.Get<WpfControls.UI.TextBox>(frmImageDrawEdit!,"textDrawText");
					Assert.AreEqual(!isAllowed,textDrawText.ReadOnly);
					Assert.AreEqual(isAllowed ? DRAWN : DRAWN_MASKED,textDrawText.Text);
					if(isAllowed) {
						textDrawText.Text="Other";
					}
					WindowRig.Get<WpfControls.UI.TextVInt>(frmImageDrawEdit!,"textLocX").Value=isAllowed ? 34 : 35;
					WindowRig.Call(frmImageDrawEdit!,"butSave_Click");
				});
				Assert.AreEqual(isAllowed ? "Other words | Other" : TEXT+" | "+DRAWN,GetStored());
				Assert.AreEqual(33,MountItems.GetItemsForMount(_mount.MountNum).Single().Xpos);
				Assert.AreEqual(isAllowed ? 34 : 35,ImageDraws.RefreshForMount(_mount.MountNum).Single().GetTextPoint().X);
			}
		}
		#endregion Edit windows
	}
}

// The gallery of FB-4c (docs/specs/fb4-revisions.md, section 4), drawn at 100% and 150% on DocScreenshots' fictional practice in a scratch
// database (DocScreenshotDb), with a scratch images folder of synthetic pictures drawn here: periapical films with their tooth numbers, a
// four-film bitewing mount (its films' teeth from the mount positions) and two photos. Pictures: Attach Images with two films selected and the
// preview of the last one; Attach Images with only the X-ray folders (FMXs and BWs) chosen for claims; the image folder's edit window with "Show when attaching
// images to a claim", unchecked and checked. Opt-in: OPMS_FB4_GALLERY names the folder (as FB4Gallery); skipped otherwise. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class FB4cGallery {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		public void Gallery_FB4c_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(FB4Gallery.VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+FB4Gallery.VARIABLE_FOLDER+" names the folder for the FB-4 pictures.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			string pathAtoZ=Path.Combine(Path.GetTempPath(),"opms_fb4c_atoz_"+Guid.NewGuid().ToString("N"));
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					long patNum=docSampleData.PatNumSelected;
					Directory.CreateDirectory(Path.Combine(pathAtoZ,"A"));
					Prefs.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
					Prefs.UpdateString(PrefName.DocPath,pathAtoZ);//the scratch database's images folder (it has its A folder)
					Cache.Refresh(InvalidType.Prefs);
					List<Def> listDefsFolders=Defs.GetDefsForCategory(DefCat.ImageCats,true);
					//a new database's folders: FMXs, BWs and Photos (db/init/new-database.sql)
					Def defFmx=listDefsFolders.Single(x => x.ItemName=="FMXs");
					Def defBws=listDefsFolders.Single(x => x.ItemName=="BWs");
					Def defPhotos=listDefsFolders.Single(x => x.ItemName=="Photos");
					InsertPictures(patNum,defFmx.DefNum,defBws.DefNum,defPhotos.DefNum);
					foreach(float scale in new[] { 1f,1.5f }) {
						string suffix="-"+(scale==1f ? "100" : "150");
						FB3Gallery.Save(folder,"fb4c-attach-images"+suffix,listSaved,listFailed,() => DrawAttachImages(patNum,scale,isSelecting:true));
						FB3Gallery.Save(folder,"fb4c-image-folder-edit"+suffix,listSaved,listFailed,() => {
							using FormDefEditImages formDefEditImages=new FormDefEditImages(defFmx);
							return FB3Gallery.DrawDialogAt(formDefEditImages,scale);
						});
					}
					//only the X-ray folders chosen for claims
					ClaimAttachImageCats.SaveShown(defFmx.DefNum,true);
					ClaimAttachImageCats.SaveShown(defBws.DefNum,true);
					FB3Gallery.Save(folder,"fb4c-attach-images-xrays-only-100",listSaved,listFailed,() => DrawAttachImages(patNum,1f,isSelecting:false));
					FB3Gallery.Save(folder,"fb4c-image-folder-edit-checked-100",listSaved,listFailed,() => {
						using FormDefEditImages formDefEditImages=new FormDefEditImages(defFmx);
						return FB3Gallery.DrawDialogAt(formDefEditImages,1f);
					});
				},TimeSpan.FromMinutes(20));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception ex) {
					listFailed.Add("The scratch database "+dbName+" was not dropped ("+ex.GetType().Name+"): drop docs_screens_* by hand.");
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
				try {
					Directory.Delete(pathAtoZ,true);
				}
				catch(IOException ex) {
					listFailed.Add("The scratch images folder was not deleted: "+ex.Message);
				}
			}
			File.WriteAllLines(Path.Combine(folder,"fb4c-gallery-failed.txt"),listFailed);
			Assert.IsTrue(listSaved.Count>0,"No picture made: "+string.Join("; ",listFailed));
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		///<summary>Attach Images drawn once every thumbnail has come; with two films selected (the second also with Ctrl) and the preview shown.</summary>
		private static Bitmap DrawAttachImages(long patNum,float scale,bool isSelecting) {
			using FormImageSelectClaimAttach form=new FormImageSelectClaimAttach();
			form.PatNum=patNum;
			return FB3Gallery.DrawDialogAt(form,scale,formShown => {
				ThumbnailPicker picker=(ThumbnailPicker)typeof(FormImageSelectClaimAttach).GetField("thumbnailPicker",FLAGS)!.GetValue(formShown)!;
				PictureBox pictureBox=(PictureBox)typeof(FormImageSelectClaimAttach).GetField("pictureBoxPreview",FLAGS)!.GetValue(formShown)!;
				WaitFor(() => picker.ListTiles.All(x => x.Bitmap!=null || x.TextNoPicture!=""),"the thumbnails");
				if(isSelecting && picker.ListTiles.Count>2) {
					picker.Select(picker.ListTiles[0],isControl:false,isShift:false);
					picker.Select(picker.ListTiles[2],isControl:true,isShift:false);
					WaitFor(() => pictureBox.Image!=null,"the preview");
				}
				DocScreenshots.Settle();
				//the pictures taller than the picker scroll: its scroll bar must show
				if(picker.AutoScrollMinSize.Height>picker.ClientSize.Height && !picker.VerticalScroll.Visible) {
					throw new InvalidOperationException("The pictures are "+picker.AutoScrollMinSize.Height+" px high in a picker of "+picker.ClientSize.Height
						+" px, with no scroll bar.");
				}
			});
		}

		private static void WaitFor(Func<bool> funcIsDone,string what) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(!funcIsDone()) {
				if(stopwatch.Elapsed>TimeSpan.FromSeconds(30)) {
					throw new TimeoutException(what+" did not come within 30 seconds");
				}
				Application.DoEvents();
				Thread.Sleep(20);
			}
		}

		#region Synthetic pictures
		///<summary>Four periapical films, a bitewing mount of four films and two photos, on dates over two years.</summary>
		private static void InsertPictures(long patNum,long defNumFmx,long defNumBws,long defNumPhotos) {
			Patient patient=Patients.GetPat(patNum);
			InsertPicture(patient,defNumFmx,DrawFilm(1,true),"2026-11-18","3","");
			InsertPicture(patient,defNumFmx,DrawFilm(2,true),"2026-11-18","14,15","");
			InsertPicture(patient,defNumFmx,DrawFilm(3,true),"2026-06-02","30","");
			InsertPicture(patient,defNumFmx,DrawFilm(4,true),"2025-06-10","","Periapical, lower front");
			Mount mount=new Mount { PatNum=patNum,DocCategory=defNumBws,DateCreated=Date("2026-06-02"),Description="Bitewings",Width=1000,Height=420,
				ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			string[] arrayTeeth=new[] { "1,2,3","30,31,32","14,15,16","17,18,19" };
			for(int i=0;i<arrayTeeth.Length;i++) {
				MountItem mountItem=new MountItem { MountNum=mount.MountNum,ItemOrder=i+1,Xpos=10+i*245,Ypos=10,Width=235,Height=400,ToothNumbers=arrayTeeth[i] };
				mountItem.MountItemNum=MountItems.Insert(mountItem);
				Document document=InsertPicture(patient,defNumBws,DrawFilm(10+i,false),"2026-06-02","","");
				Document documentOld=document.Copy();
				document.MountItemNum=mountItem.MountItemNum;
				Documents.Update(document,documentOld);
			}
			InsertPicture(patient,defNumPhotos,DrawPhoto(1),"2026-11-18","","Smile, front");
			InsertPicture(patient,defNumPhotos,DrawPhoto(2),"2025-06-10","","Smile, front");
		}

		private static DateTime Date(string text) {
			return DateTime.ParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		private static Document InsertPicture(Patient patient,long defNum,Bitmap bitmap,string date,string teeth,string description) {
			string path=Path.Combine(Path.GetTempPath(),"opms_fb4c_"+Guid.NewGuid().ToString("N")+".jpg");
			try {
				using(bitmap) {
					bitmap.Save(path,ImageFormat.Jpeg);
				}
				Document document=ImageStore.Import(path,defNum,patient);
				Document documentOld=document.Copy();
				document.DateCreated=Date(date);
				document.ToothNumbers=teeth;
				document.Description=description;
				Documents.Update(document,documentOld);
				return document;
			}
			finally {
				File.Delete(path);
			}
		}

		///<summary>A film: dark, with two or three teeth, a lighter crown and a filling on some; portrait for a periapical, landscape-ish for a bitewing.</summary>
		internal static Bitmap DrawFilm(int seed,bool isPeriapical) {
			int width=isPeriapical ? 300 : 260;
			int height=isPeriapical ? 400 : 440;
			Bitmap bitmap=new Bitmap(width,height);
			using Graphics g=Graphics.FromImage(bitmap);
			g.SmoothingMode=SmoothingMode.AntiAlias;
			using(LinearGradientBrush brushBack=new LinearGradientBrush(new Rectangle(0,0,width,height),Color.FromArgb(28,28,28),Color.FromArgb(62,62,62),90f)) {
				g.FillRectangle(brushBack,0,0,width,height);
			}
			Random random=new Random(seed);
			int count=isPeriapical ? 2+seed%2 : 3;
			int widthTooth=width/(count+1);
			for(int i=0;i<count;i++) {
				int x=widthTooth/2+i*widthTooth+random.Next(-6,6);
				int top=isPeriapical ? 40 : 30;
				int gray=150+random.Next(0,50);
				using SolidBrush brushTooth=new SolidBrush(Color.FromArgb(gray,gray,gray));
				using GraphicsPath path=new GraphicsPath();
				path.AddBezier(x,top+30,x+widthTooth*0.1f,top,x+widthTooth*0.8f,top,x+widthTooth*0.9f,top+30);
				path.AddLine(x+widthTooth*0.9f,top+30,x+widthTooth*0.75f,height-40);
				path.AddLine(x+widthTooth*0.75f,height-40,x+widthTooth*0.25f,height-40);
				path.CloseFigure();
				g.FillPath(brushTooth,path);
				using SolidBrush brushPulp=new SolidBrush(Color.FromArgb(90,90,90));
				g.FillEllipse(brushPulp,x+widthTooth*0.4f,top+70,widthTooth*0.12f,height-170);
				if(random.Next(0,3)==0) {
					using SolidBrush brushFilling=new SolidBrush(Color.FromArgb(245,245,245));
					g.FillEllipse(brushFilling,x+widthTooth*0.3f,top+12,widthTooth*0.35f,28);
				}
			}
			return bitmap;
		}

		///<summary>A photo: a warm background and a row of light teeth.</summary>
		private static Bitmap DrawPhoto(int seed) {
			Bitmap bitmap=new Bitmap(480,320);
			using Graphics g=Graphics.FromImage(bitmap);
			g.SmoothingMode=SmoothingMode.AntiAlias;
			g.Clear(Color.FromArgb(178,92,92));
			using SolidBrush brushLip=new SolidBrush(Color.FromArgb(150,60,70));
			g.FillEllipse(brushLip,60,80,360,170);
			using SolidBrush brushMouth=new SolidBrush(Color.FromArgb(60,20,25));
			g.FillEllipse(brushMouth,100,110,280,110);
			using SolidBrush brushTooth=new SolidBrush(Color.FromArgb(240,236,222));
			for(int i=0;i<6;i++) {
				g.FillRectangle(brushTooth,128+i*38+seed,118,34,46);
			}
			return bitmap;
		}
		#endregion Synthetic pictures
	}
}

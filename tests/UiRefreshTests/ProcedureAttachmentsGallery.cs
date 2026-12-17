// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): Attachments for the Claim as FitGallery draws it, filled with fictional
// procedures and pictures (state pa-provider: the signed-in user is the procedures' provider, Complete offered, the API's suggestions ticked;
// state pa-assistant: someone else, Complete not offered and the line saying who completes). The pictures are drawn here (grey films with
// teeth-like shapes); nothing is read from a database or the API. MakeData is also the window tests' data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace UiRefreshTests {
	public static class ProcedureAttachmentsGallery {
		public const string WINDOW="OpenPmsDental.FormProcedureAttachments";
		public const string STATE_PROVIDER="pa-provider";
		public const string STATE_ASSISTANT="pa-assistant";
		public const long PROV_NUM=3;
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window,string state) {
			if(window!=WINDOW || (state!=STATE_PROVIDER && state!=STATE_ASSISTANT)) {
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			ThumbnailPicker thumbnailPicker=(ThumbnailPicker)form.GetType().GetField("thumbnailPicker",FLAGS)!.GetValue(form)!;
			//the picker's pixels at the gallery's scale, as the window's Load gives it its LayoutManager's
			string textScale=Environment.GetEnvironmentVariable("OPMS_UI_FIT_GALLERY_SCALE")??"";
			float scale=textScale.Trim()=="" ? 1f : float.Parse(textScale.Trim(),System.Globalization.CultureInfo.InvariantCulture);
			thumbnailPicker.FuncScale=x => (int)Math.Round(x*scale);
			thumbnailPicker.FuncScaleF=x => x*scale;
			Fill(form,MakeData(),state==STATE_PROVIDER ? PROV_NUM : 0);
			int size=thumbnailPicker.SizePicture;
			//the provider's abbreviation, which the window reads from the providers' cache (none in the gallery)
			OpenPmsDental.UI.GridOD gridProcs=(OpenPmsDental.UI.GridOD)form.GetType().GetField("gridProcs",FLAGS)!.GetValue(form)!;
			gridProcs.BeginUpdate();
			foreach(OpenPmsDental.UI.GridRow gridRow in gridProcs.ListGridRows) {
				gridRow.Cells[5].Text="DOC1";
			}
			gridProcs.EndUpdate();
			if(state==STATE_ASSISTANT) {
				Label labelHint=(Label)form.GetType().GetField("labelHint",FLAGS)!.GetValue(form)!;
				labelHint.Text=labelHint.Text.Replace("Only the procedure's provider","Only DOC1, the procedure's provider,");
			}
			int index=0;
			foreach(ThumbnailPicker.Tile tile in thumbnailPicker.ListTiles) {
				thumbnailPicker.SetBitmap(tile,DrawFilm(size,index),"");
				index++;
			}
		}

		///<summary>Fills the window as its Load does, with userProvNum as the signed-in user's provider.</summary>
		public static void Fill(Form form,ProcedureAttachmentsWindowData data,long userProvNum) {
			form.GetType().GetField("_userProvNum",FLAGS)!.SetValue(form,userProvNum);
			//the window scanner builds the form without its constructor's field initializers
			if(form.GetType().GetField("_dictTiles",FLAGS)!.GetValue(form)==null) {
				form.GetType().GetField("_dictTiles",FLAGS)!.SetValue(form,new Dictionary<long,ThumbnailPicker.Tile>());
			}
			if(form.GetType().GetField("_cancellationTokenSource",FLAGS)!.GetValue(form)==null) {
				form.GetType().GetField("_cancellationTokenSource",FLAGS)!.SetValue(form,new System.Threading.CancellationTokenSource());
			}
			form.GetType().GetField("_indexShown",FLAGS)!.SetValue(form,-1);
			ThumbnailPicker thumbnailPicker=(ThumbnailPicker)form.GetType().GetField("thumbnailPicker",FLAGS)!.GetValue(form)!;
			thumbnailPicker.IsClickToggling=true;
			form.GetType().GetMethod("FillData",FLAGS)!.Invoke(form,new object[] { data });
		}

		///<summary>A crown on tooth 3 and its build-up, both waiting for provider 3 (the crown with the API's suggestions), and a prophylaxis that
		///needs nothing; the patient's pictures: bitewings, periapicals and a panoramic film over two folders.</summary>
		public static ProcedureAttachmentsWindowData MakeData() {
			DateTime dateProc=new DateTime(2026,12,14);
			ProcedureAttachmentsWindowData data=new ProcedureAttachmentsWindowData { PatNum=1 };
			data.ListDefsFolders.Add(new Def { DefNum=21,ItemName="BWs",Category=DefCat.ImageCats });
			data.ListDefsFolders.Add(new Def { DefNum=22,ItemName="FMXs",Category=DefCat.ImageCats });
			data.ListDefsFolders.Add(new Def { DefNum=23,ItemName="Pano",Category=DefCat.ImageCats });
			data.ListDocuments.Add(MakeDocument(101,21,new DateTime(2026,11,2),"2,3,4,5,28,29,30,31"));
			data.ListDocuments.Add(MakeDocument(102,21,new DateTime(2025,10,20),"2,3,4,5,28,29,30,31"));
			data.ListDocuments.Add(MakeDocument(103,22,new DateTime(2026,11,2),"2,3,4"));
			data.ListDocuments.Add(MakeDocument(104,22,new DateTime(2026,6,15),"3,4,5"));
			data.ListDocuments.Add(MakeDocument(105,22,new DateTime(2026,6,15),"12,13,14"));
			data.ListDocuments.Add(MakeDocument(106,23,new DateTime(2026,3,9),""));
			ProcedureAttachments crown=new ProcedureAttachments { ProcNum=501,PatNum=1,ProvNum=PROV_NUM,ProcCode="D2740",State=ProcedureAttachmentsClient.StateNeeded,
				SuggestedDocNums=new List<long> { 101,103,106 },Missing=new List<string> { "RB","03" } };
			crown.Requirements.Add(new ProcedureAttachmentsRequirementsItem { Ordinal=1,PayerNum=11,Required=new List<string> { "RB","03" } });
			crown.Requirements.Add(new ProcedureAttachmentsRequirementsItem { Ordinal=2,PayerNum=12,Required=new List<string> { "RB" },
				Recommended=new List<string> { "XP" } });
			ProcedureAttachments buildUp=new ProcedureAttachments { ProcNum=502,PatNum=1,ProvNum=PROV_NUM,ProcCode="D2950",State=ProcedureAttachmentsClient.StateDraft,
				DocNums=new List<long> { 103 },Narrative="",Missing=new List<string> { "03" } };
			buildUp.Requirements.Add(new ProcedureAttachmentsRequirementsItem { Ordinal=1,PayerNum=11,Required=new List<string> { "RB","03" } });
			ProcedureAttachments prophy=new ProcedureAttachments { ProcNum=503,PatNum=1,ProvNum=PROV_NUM,ProcCode="D1110",State=ProcedureAttachmentsClient.StateNotNeeded };
			data.ListEntries.Add(MakeEntry(crown,dateProc,"3","Crown - porcelain/ceramic"));
			data.ListEntries.Add(MakeEntry(buildUp,dateProc,"3","Core buildup, including any pins"));
			data.ListEntries.Add(MakeEntry(prophy,dateProc,"","Prophylaxis - adult"));
			data.SetInitialChoices();
			return data;
		}

		private static Document MakeDocument(long docNum,long defNum,DateTime dateCreated,string toothNumbers) {
			return new Document { DocNum=docNum,DocCategory=defNum,DateCreated=dateCreated,ToothNumbers=toothNumbers,FileName="film"+docNum+".jpg",
				ImgType=ImageType.Radiograph,Description="" };
		}

		private static ProcedureAttachmentsEntry MakeEntry(ProcedureAttachments procedureAttachments,DateTime dateProc,string toothText,string descript) {
			return new ProcedureAttachmentsEntry { ProcNum=procedureAttachments.ProcNum,ProvNum=procedureAttachments.ProvNum,ProcDate=dateProc,
				ProcCode=procedureAttachments.ProcCode??"",ToothText=toothText,Descript=descript,Attachments=procedureAttachments,ETag="\"pa1\"" };
		}

		///<summary>A grey film with light teeth-like shapes, square, for the gallery only.</summary>
		private static Bitmap DrawFilm(int size,int seed) {
			Bitmap bitmap=new Bitmap(size,size);
			using Graphics g=Graphics.FromImage(bitmap);
			g.SmoothingMode=SmoothingMode.AntiAlias;
			using(SolidBrush solidBrushBack=new SolidBrush(Color.FromArgb(40,40,44))) {
				g.FillRectangle(solidBrushBack,0,0,size,size);
			}
			int count=seed%3==2 ? 8 : 3;
			float width=(float)size/(count+1);
			using SolidBrush solidBrushTooth=new SolidBrush(Color.FromArgb(200,200,196));
			for(int i=0;i<count;i++) {
				float x=width*(i+0.5f);
				g.FillEllipse(solidBrushTooth,x,size*0.15f,width*0.85f,size*0.3f);
				g.FillEllipse(solidBrushTooth,x,size*0.55f,width*0.85f,size*0.3f);
			}
			return bitmap;
		}
	}
}

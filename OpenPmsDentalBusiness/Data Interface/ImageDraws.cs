using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class ImageDraws{
		#region Methods - Get
		///<summary>All drawings for a single document, the older first: the later one covers the earlier. None for number 0, which every drawing of a whole mount has.</summary>
		public static List<ImageDraw> RefreshForDoc(long docNum){
			SettleDrawings();
			if(docNum<=0) {
				return new List<ImageDraw>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ImageDraw>>(MethodBase.GetCurrentMethod(),docNum);
			}
			string command="SELECT * FROM imagedraw WHERE DocNum = "+POut.Long(docNum)+" ORDER BY ImageDrawNum";
			return Crud.ImageDrawCrud.SelectMany(command);
		}

		///<summary>All drawings for a single mount, the older first. None for number 0, which every drawing of a single image has, of all patients.</summary>
		public static List<ImageDraw> RefreshForMount(long mountNum){
			SettleDrawings();
			if(mountNum<=0) {
				return new List<ImageDraw>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ImageDraw>>(MethodBase.GetCurrentMethod(),mountNum);
			}
			string command="SELECT * FROM imagedraw WHERE MountNum = "+POut.Long(mountNum)+" ORDER BY ImageDrawNum";
			return Crud.ImageDrawCrud.SelectMany(command);
		}

		///<summary>MA-ROUTE-IMAGES: before the drawings are read: those of this screen are stored first, or the user gave them up.</summary>
		private static void SettleDrawings() {
			if(Api.ImagesArea.ImagesCalls.IsOn()) {
				Api.ImagesArea.DrawingSaves.Settle();
			}
		}
		/*
		///<summary>Gets one ImageDraw from the db.</summary>
		public static ImageDraw GetOne(long imageDrawNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<ImageDraw>(MethodBase.GetCurrentMethod(),imageDrawNum);
			}
			return Crud.ImageDrawCrud.SelectOne(imageDrawNum);
		}*/
		#endregion Methods - Get
		#region Methods - Modify
		///<summary></summary>
		public static long Insert(ImageDraw imageDraw){
			if(Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: behind the screen, one after the other
				Api.ImagesArea.DrawingSaves.Insert(imageDraw);
				return imageDraw.ImageDrawNum;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				imageDraw.ImageDrawNum=Meth.GetLong(MethodBase.GetCurrentMethod(),imageDraw);
				return imageDraw.ImageDrawNum;
			}
			return Crud.ImageDrawCrud.Insert(imageDraw);
		}

		///<summary></summary>
		public static void Update(ImageDraw imageDraw){
			if(Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES
				Api.ImagesArea.DrawingSaves.Update(imageDraw);
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),imageDraw);
				return;
			}
			Crud.ImageDrawCrud.Update(imageDraw);
		}

		///<summary></summary>
		public static void Delete(long imageDrawNum) {
			if(Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES
				Api.ImagesArea.DrawingSaves.Delete(imageDrawNum);
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),imageDrawNum);
				return;
			}
			Crud.ImageDrawCrud.Delete(imageDrawNum);
		}

		///<summary>Nothing for number 0: those are the drawings of the mounts, of all patients.</summary>
		public static void DeleteByDocNum(long docNum) {
			Api.ImagesArea.ImagesCalls.CheckDirect("ImageDraws.DeleteByDocNum");
			if(docNum<=0) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),docNum);
				return;
			}
			string command="DELETE FROM imagedraw WHERE DocNum="+POut.Long(docNum);
			Db.NonQ(command);
		}

		///<summary>Nothing for number 0, as DeleteByDocNum.</summary>
		public static void DeleteByDocNumAndVendor(long docNum,EnumImageAnnotVendor enumImageAnnotVendor) {
			Api.ImagesArea.ImagesCalls.CheckDirect("ImageDraws.DeleteByDocNumAndVendor");
			if(docNum<=0) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),docNum,enumImageAnnotVendor);
				return;
			}
			string command="DELETE FROM imagedraw WHERE DocNum="+POut.Long(docNum)+" AND ImageAnnotVendor="+POut.Enum(enumImageAnnotVendor);
			Db.NonQ(command);
		}
		#endregion Methods - Modify
		
		#region Methods - Helper Logic
		/*
		///<summary></summary>
		public static double ImageScale(MountItem mountItem,Bitmap bitmap,Document document) {
			double zoomOrig;
			if(document.CropW==0) {
				float ratioCropWtoH=(float)mountItem.Width/(float)mountItem.Height;
				bool isWide=false;
				if((double)bitmap.Width/bitmap.Height > ratioCropWtoH) {
					isWide=true;
				}
				if(isWide) {
					zoomOrig=(double)mountItem.Width/(double)bitmap.Width;
				}
				else {
					zoomOrig=(double)mountItem.Height/(double)bitmap.Height;
				}
			}
			else {
				zoomOrig=(double)mountItem.Width/(double)document.CropW;
			}
			zoomOrig=Math.Round(zoomOrig,3);
			return zoomOrig;
		}*/

		///<summary>Calculates in pixels, which separately get converted according to scale.</summary>
		public static float CalcLengthLine(List<PointF> listPointFs){
			float lengthTotal=0;
			for(int p=1;p<listPointFs.Count;p++){
				float x1=listPointFs[p-1].X;
				float y1=listPointFs[p-1].Y;
				float x2=listPointFs[p].X;
				float y2=listPointFs[p].Y;
				float lengthLine=(float)Math.Sqrt(Math.Pow(x2-x1,2)+Math.Pow(y2-y1,2));
				lengthTotal+=lengthLine;
			}
			return lengthTotal;
		}

		#endregion


	}
}
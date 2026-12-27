// The generated pictures of a measurement: X-rays the size of an intraoral sensor's, a panoramic picture, photos and one large photo, all
// drawn by the test (gradients and noise, so they compress about as real ones do), with their rows in document, mount and mountitem.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using MySqlConnector;

namespace PerfTests {
	internal static class PerfPictures {
		private const int WIDTH_XRAY=1300;
		private const int HEIGHT_XRAY=1700;
		//The image categories of a new database.
		private const long CATEGORY_BITEWINGS=179;
		private const long CATEGORY_FULL_MOUTH=180;
		private const long CATEGORY_PANO=181;
		private const long CATEGORY_PHOTOS=182;

		internal static void Write(PerfDb perfDb) {
			for(char letter='A';letter<='Z';letter++) {
				Directory.CreateDirectory(Path.Combine(perfDb.AtoZFolder,letter.ToString()));
			}
			using MySqlConnection connection=PerfDb.Open(perfDb.Name);
			PerfDb.Exec(connection,"SET SESSION sql_mode=''");
			string folder=GetPatientFolder(perfDb,connection,PerfDb.PATNUM_IMAGES);
			long docNum=1;
			WriteMount(connection,folder,PerfDb.PATNUM_IMAGES,PerfDb.MOUNTNUM_18,CATEGORY_FULL_MOUTH,"Full mouth",6,3,ref docNum);//1 to 18
			for(int i=0;i<40;i++) {//19 to 58
				bool isXray=i%2==0;
				WriteDocument(connection,folder,PerfDb.PATNUM_IMAGES,docNum++,isXray ? CATEGORY_BITEWINGS : CATEGORY_PHOTOS,isXray ? 1 : 2,0,
					isXray ? WIDTH_XRAY : 1600,isXray ? HEIGHT_XRAY : 1200,!isXray);
			}
			WriteDocument(connection,folder,PerfDb.PATNUM_IMAGES,docNum++,CATEGORY_PHOTOS,2,0,6000,4000,true);//59
			WriteDocument(connection,folder,PerfDb.PATNUM_IMAGES,docNum++,CATEGORY_PANO,1,0,2900,1500,false);//60
			folder=GetPatientFolder(perfDb,connection,PerfDb.PATNUM_FEW_IMAGES);
			WriteMount(connection,folder,PerfDb.PATNUM_FEW_IMAGES,PerfDb.MOUNTNUM_4,CATEGORY_BITEWINGS,"Bitewings",4,1,ref docNum);
			WriteDocument(connection,folder,PerfDb.PATNUM_FEW_IMAGES,docNum++,CATEGORY_PANO,1,0,2900,1500,false);
		}

		private static string GetPatientFolder(PerfDb perfDb,MySqlConnection connection,long patNum) {
			using MySqlCommand command=new MySqlCommand("SELECT ImageFolder FROM patient WHERE PatNum="+patNum,connection);
			string name=(string)command.ExecuteScalar();
			string folder=Path.Combine(perfDb.AtoZFolder,name.Substring(0,1),name);
			Directory.CreateDirectory(folder);
			return folder;
		}

		private static void WriteMount(MySqlConnection connection,string folder,long patNum,long mountNum,long category,string description,int columns,int rows,
			ref long docNum)
		{
			PerfDb.Exec(connection,"INSERT INTO mount (MountNum,PatNum,DocCategory,DateCreated,Description,Width,Height,ColorBack,ColorFore,ColorTextBack) VALUES ("+mountNum+","
				+patNum+","+category+",DATE_SUB(NOW(),INTERVAL 30 DAY),'"+description+"',"+columns*WIDTH_XRAY+","+rows*HEIGHT_XRAY+",-16777216,-1,-16777216)");
			for(int i=0;i<columns*rows;i++) {
				long mountItemNum=mountNum*100+i;
				PerfDb.Exec(connection,"INSERT INTO mountitem (MountItemNum,MountNum,Xpos,Ypos,ItemOrder,Width,Height) VALUES ("+mountItemNum+","+mountNum+","
					+i%columns*WIDTH_XRAY+","+i/columns*HEIGHT_XRAY+","+(i+1)+","+WIDTH_XRAY+","+HEIGHT_XRAY+")");
				WriteDocument(connection,folder,patNum,docNum++,category,1,mountItemNum,WIDTH_XRAY,HEIGHT_XRAY,false);
			}
		}

		private static void WriteDocument(MySqlConnection connection,string folder,long patNum,long docNum,long category,int imageType,long mountItemNum,int width,
			int height,bool isColor)
		{
			string fileName="Synthetic"+docNum.ToString(CultureInfo.InvariantCulture)+".jpg";
			WritePicture(Path.Combine(folder,fileName),width,height,isColor,(int)docNum);
			PerfDb.Exec(connection,"INSERT INTO document (DocNum,Description,DateCreated,DocCategory,PatNum,FileName,ImgType,MountItemNum,DateTStamp) VALUES ("+docNum
				+",'Synthetic "+docNum+"',DATE_SUB(NOW(),INTERVAL "+(30+docNum)+" DAY),"+category+","+patNum+",'"+fileName+"',"+imageType+","+mountItemNum
				+",DATE_SUB(NOW(),INTERVAL 20 DAY))");
		}

		///<summary>A soft gradient with a few round shapes and sensor noise.</summary>
		private static void WritePicture(string path,int width,int height,bool isColor,int seed) {
			Random random=new Random(seed);
			byte[] arrayNoise=new byte[65536];
			random.NextBytes(arrayNoise);
			double[] arrayX=Enumerable.Range(0,4).Select(x => random.NextDouble()*width).ToArray();
			double[] arrayY=Enumerable.Range(0,4).Select(x => random.NextDouble()*height).ToArray();
			using Bitmap bitmap=new Bitmap(width,height,PixelFormat.Format24bppRgb);
			BitmapData bitmapData=bitmap.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,PixelFormat.Format24bppRgb);
			byte[] arrayRow=new byte[bitmapData.Stride];
			int index=0;
			for(int y=0;y<height;y++) {
				for(int x=0;x<width;x++) {
					double value=60+60.0*y/height;
					for(int i=0;i<4;i++) {
						double distance=((x-arrayX[i])*(x-arrayX[i])+(y-arrayY[i])*(y-arrayY[i]))/(0.02*width*height);
						if(distance<1) {
							value+=90*(1-distance);
						}
					}
					value+=arrayNoise[index++&65535]%9-4;
					byte gray=(byte)Math.Clamp(value,0,255);
					arrayRow[x*3]=gray;
					arrayRow[x*3+1]=isColor ? (byte)(gray*4/5) : gray;
					arrayRow[x*3+2]=isColor ? (byte)Math.Min(255,gray+40) : gray;
				}
				Marshal.Copy(arrayRow,0,bitmapData.Scan0+y*bitmapData.Stride,arrayRow.Length);
			}
			bitmap.UnlockBits(bitmapData);
			using EncoderParameters encoderParameters=new EncoderParameters(1);
			encoderParameters.Param[0]=new EncoderParameter(Encoder.Quality,90L);
			bitmap.Save(path,ImageCodecInfo.GetImageEncoders().First(x => x.FormatID==ImageFormat.Jpeg.Guid),encoderParameters);
		}
	}
}

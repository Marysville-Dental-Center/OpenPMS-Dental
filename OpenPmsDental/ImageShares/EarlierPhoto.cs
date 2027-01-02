// The earlier photo of the same view, faintly over the camera's live picture (docs/specs/share-images.md, section 7). It is painted over the picture, never into it: no photo and no frozen picture ever holds it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading;
using System.Threading.Tasks;
using ImagingCapture.Photo;

namespace OpenPmsDental.ImageShares {
	///<summary>Image: the whole earlier photo, mirrored as its record has it, neither cropped nor turned: as the camera saw it. It is the taker's to dispose.</summary>
	public sealed class EarlierPhoto {
		public Image Image { get; }
		public long DocNum { get; }
		public DateTime? DateTaken { get; }

		public EarlierPhoto(Image image,long docNum,DateTime? dateTaken) {
			Image=image;
			DocNum=docNum;
			DateTaken=dateTaken;
		}
	}

	///<summary>Where the camera session finds the earlier photo of the view that is taken next.</summary>
	public interface IEarlierPhotos {
		///<summary>Null when there is none. photoSlot is null for a quick photo.</summary>
		Task<EarlierPhoto?> GetAsync(PhotoSlot? photoSlot,CancellationToken cancellationToken);
	}

	///<summary>Used on the window's thread alone.</summary>
	public sealed class EarlierPhotoOverlay:IDisposable {
		public const int PercentDefault=35;
		public const int PercentMin=10;
		public const int PercentMax=80;
		private EarlierPhoto? _earlierPhoto;
		private int _percent=PercentDefault;
		///<summary>The photo at the size it is painted in, already faint: made once, painted at every frame.</summary>
		private Bitmap? _bitmapFaint;

		public EarlierPhoto? EarlierPhoto => _earlierPhoto;
		public bool IsOn { get; set; }=true;

		public int Percent {
			get { return _percent; }
			set {
				_percent=Math.Clamp(value,PercentMin,PercentMax);
				ForgetFaint();
			}
		}

		///<summary>Another view, or null for none. The one before is disposed. On and the strength stay as staff set them.</summary>
		public void Set(EarlierPhoto? earlierPhoto) {
			_earlierPhoto?.Image.Dispose();
			_earlierPhoto=earlierPhoto;
			ForgetFaint();
		}

		private void ForgetFaint() {
			_bitmapFaint?.Dispose();
			_bitmapFaint=null;
		}

		///<summary>The place of a picture in a control that shows it whole and in the middle, as PictureBoxSizeMode.Zoom does.</summary>
		public static Rectangle GetPlace(Size sizePicture,Rectangle rectangle) {
			if(sizePicture.Width<1 || sizePicture.Height<1 || rectangle.Width<1 || rectangle.Height<1) {
				return Rectangle.Empty;
			}
			double ratio=Math.Min(rectangle.Width/(double)sizePicture.Width,rectangle.Height/(double)sizePicture.Height);
			int width=(int)(sizePicture.Width*ratio);
			int height=(int)(sizePicture.Height*ratio);
			return new Rectangle(rectangle.X+(rectangle.Width-width)/2,rectangle.Y+(rectangle.Height-height)/2,width,height);
		}

		///<summary>Over the live picture of that size, shown in rectangle. A photo of another shape lies whole in the middle of the live one.</summary>
		public void Paint(Graphics g,Size sizeLive,Rectangle rectangle) {
			if(!IsOn || _earlierPhoto==null) {
				return;
			}
			Rectangle place=GetPlace(_earlierPhoto.Image.Size,GetPlace(sizeLive,rectangle));
			if(place.Width<1 || place.Height<1) {
				return;
			}
			if(_bitmapFaint==null || _bitmapFaint.Size!=place.Size) {
				ForgetFaint();
				_bitmapFaint=MakeFaint(_earlierPhoto.Image,place.Size,_percent);
			}
			g.DrawImage(_bitmapFaint,place);
		}

		private static Bitmap MakeFaint(Image image,Size size,int percent) {
			Bitmap bitmap=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
			using Graphics g=Graphics.FromImage(bitmap);
			using ImageAttributes imageAttributes=new ImageAttributes();
			imageAttributes.SetColorMatrix(new ColorMatrix { Matrix33=percent/100f });
			imageAttributes.SetWrapMode(WrapMode.TileFlipXY);//no pale edge where it is made smaller
			g.InterpolationMode=InterpolationMode.HighQualityBicubic;
			g.PixelOffsetMode=PixelOffsetMode.Half;
			g.DrawImage(image,new Rectangle(Point.Empty,size),0,0,image.Width,image.Height,GraphicsUnit.Pixel,imageAttributes);
			return bitmap;
		}

		public void Dispose() {
			Set(null);
		}
	}
}

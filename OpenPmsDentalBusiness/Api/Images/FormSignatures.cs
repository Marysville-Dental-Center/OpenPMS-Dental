// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 3.9, 3.11 and 4.4): what was done in a signature box of a sheet or an eForm, as the OpenPMS API takes it
// (FormBoxSignature). The API binds pen strokes and electronic signatures to the form's values itself, under the key the program uses; a signature pad encrypts by
// itself, so its text goes with the fingerprint of the values it was made over.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using OpenPmsDental.UI;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>A signature box of the window, for its save.</summary>
	public sealed class FormBoxSave {
		///<summary>Its field in the form being saved.</summary>
		public object Field { get; }
		///<summary>What was done in it, for the key text of the values as this save leaves them; null for nothing (FormSignatures.ToSent).</summary>
		public Func<string,JsonObject?> FuncGetSent { get; }
		///<summary>Somebody signs who signed in with Change User, also when that is the signed-in user.</summary>
		public bool IsSignerChanged { get; set; }
		///<summary>That person, null for the signed-in user.</summary>
		public ApiSigner? Signer { get; set; }
		public bool IsSignerByDomain { get; set; }

		public FormBoxSave(object field,Func<string,JsonObject?> funcGetSent) {
			Field=field;
			FuncGetSent=funcGetSent;
		}
	}

	///<summary>Puts what was done in the signature boxes of one window into its requests, with who signs. Remembers what it sent, for a save whose answer was lost.</summary>
	public sealed class BoxSignatures {
		private readonly Dictionary<object,string> _dictSent=new Dictionary<object,string>(ReferenceEqualityComparer.Instance);

		///<summary>The last save is known to be stored, or not: nothing is remembered of it.</summary>
		public void Forget() {
			_dictSent.Clear();
		}

		///<summary>listFields: each signature box's field with its part of the request. keyText: as FormBoxSave.FuncGetSent. listSigners: who signs beside the signed-in user, for the
		///request's header. Returns whether anything was done in a box that is not stored yet.</summary>
		public bool Put(List<(object field,JsonObject json)> listFields,List<FormBoxSave> listBoxes,string keyText,out List<ApiSigner> listSigners) {
			List<(FormBoxSave box,JsonObject signature)> listDone=new List<(FormBoxSave,JsonObject)>();
			foreach((object field,JsonObject json) in listFields) {
				FormBoxSave? formBoxSave=listBoxes.Find(x => ReferenceEquals(x.Field,field));
				JsonObject? jsonObjectSignature=formBoxSave?.FuncGetSent(keyText);
				if(jsonObjectSignature==null) {
					continue;
				}
				string sent=jsonObjectSignature.ToJsonString()+" "+FormSignatures.GetKeySha256(keyText);
				if(_dictSent.TryGetValue(field,out string? sentBefore) && sentBefore==sent) {
					continue;//stored already by the save whose answer was lost
				}
				_dictSent[field]=sent;
				json["Signature"]=jsonObjectSignature;
				listDone.Add((formBoxSave!,jsonObjectSignature));
			}
			listSigners=PutSigners(listDone);
			return listDone.Count>0;
		}

		///<summary>Names the person at each box once somebody signs who signed in with Change User, because a box that names nobody is then the first of them.</summary>
		private static List<ApiSigner> PutSigners(List<(FormBoxSave box,JsonObject signature)> listDone) {
			List<ApiSigner> listSigners=new List<ApiSigner>();
			List<(FormBoxSave box,JsonObject signature)> listSigned=listDone.FindAll(x => x.signature["Clear"]==null);
			if(!listSigned.Exists(x => x.box.IsSignerChanged)) {
				return listSigners;
			}
			foreach((FormBoxSave box,JsonObject signature) in listSigned) {
				ApiSigner? apiSigner=box.IsSignerChanged ? box.Signer??new ApiSigner(ImagesCalls.GetSession()) : null;
				if(apiSigner!=null && !listSigners.Exists(x => x.UserNum==apiSigner.UserNum)) {
					listSigners.Add(apiSigner);
				}
				signature["SignerUserNum"]=apiSigner?.UserNum??ImagesCalls.GetSession().UserNum;
				if(box.IsSignerChanged && box.IsSignerByDomain) {
					signature["SignerByDomain"]=true;
				}
			}
			return listSigners;
		}
	}

	public static class FormSignatures {
		///<summary>What was done in the box since the form was loaded; null when nothing was: the box keeps its signature. keyText: the values of the form as this save leaves
		///them, joined as the signature's key. Throws Helper32Exception when a pad's signature was lost with its helper.</summary>
		public static JsonObject? ToSent(SignatureBoxWrapper signatureBoxWrapper,string keyText) {
			if(!signatureBoxWrapper.GetSigChanged()) {
				return null;
			}
			if(signatureBoxWrapper.GetSigIsTopaz()) {
				string signature=signatureBoxWrapper.GetSignature(keyText);
				return signature=="" ? MakeCleared() : new JsonObject { ["Device"]=new JsonObject { ["Signature"]=signature,["KeySha256"]=GetKeySha256(keyText) } };
			}
			List<List<PointF>>? listStrokes=signatureBoxWrapper.GetStrokes(out SizeF sizeBox);
			if(listStrokes==null) {//the E button's text: the API writes it again with the same time
				return new JsonObject { ["Digital"]=true,["DigitalAt"]=ToText(signatureBoxWrapper.DateTimeDigital) };
			}
			return listStrokes.Count==0 ? MakeCleared() : ToSent(listStrokes,sizeBox);
		}

		///<summary>A drawing. A point just outside the box, which a pen can reach, is on its edge.</summary>
		public static JsonObject ToSent(List<List<PointF>> listStrokes,SizeF sizeBox) {
			return new JsonObject {
				["Strokes"]=new JsonArray(listStrokes.Select(x => (JsonNode?)new JsonArray(x.Select(y => (JsonNode?)new JsonArray(ToCoordinate(y.X),ToCoordinate(y.Y))).ToArray()))
					.ToArray()),
				["BoxWidth"]=JsonValue.Create((decimal)sizeBox.Width),["BoxHeight"]=JsonValue.Create((decimal)sizeBox.Height),
			};
		}

		public static JsonObject MakeCleared() {
			return new JsonObject { ["Clear"]=true };
		}

		///<summary>The fingerprint of the text a pad encrypted with.</summary>
		public static string GetKeySha256(string keyText) {
			return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(keyText))).ToLowerInvariant();
		}

		private static JsonNode? ToCoordinate(float value) {
			return JsonValue.Create(Math.Round((decimal)Math.Clamp(value,0f,100000f),1));
		}

		private static string? ToText(DateTime dateTime) {
			return Email.ApiEmail.ToDateTimeOffset(dateTime)?.ToString("yyyy-MM-dd'T'HH:mm:sszzz",System.Globalization.CultureInfo.InvariantCulture);
		}
	}
}

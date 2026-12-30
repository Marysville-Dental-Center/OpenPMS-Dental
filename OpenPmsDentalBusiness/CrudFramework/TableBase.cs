using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	/// <summary>The base class for classes that correspond to a table in the database.  Make sure to mark each derived class [Serializable].</summary>
	abstract public class TableBase {
		private bool isNew;
		private object _tagOD;
		///<summary>API-ROWS: the columns that the OpenPMS API's answer was without (Api.Rows.ApiLeftOut); null for a row with all of them, as every row of the database is. Never changed once set:
		///a copy of the row (MemberwiseClone) has the same.</summary>
		private string[] _arrayColumnsNotKnown;

		///<summary>Not a db column.  Always false by default.  Will only be true if explicitly set to true by programmer.  When CRUD grabs a table from db, it is naturally set to False.  Once set, this value is not used by the CRUD in any manner.  Just used by the programmer for making decisions about whether to Insert or Update.</summary>
		public bool IsNew {
			get { return isNew; }
			set { isNew = value; }
		}

		///<summary>Not a db column.  Tag can be useful when you need to associate this object to another object and do not have a control Tag.</summary>
		[XmlIgnore]
		public object TagOD {
			get{ return _tagOD;}
			set{ _tagOD = value;}
		}

		[XmlElement(nameof(TagOD))]
		public DtoObject TagODXml {
			get {
				if(TagOD==null) {
					return null;
				}
				return new DtoObject(TagOD,TagOD.GetType());
			}
			set {
				if(value==null) {
					TagOD=null;
					return;
				}
				TagOD=value.Obj;
			}
		}

		///<summary>Whether the row came without this column, so that its field is empty for no other reason.</summary>
		internal bool IsColumnNotKnown(string column) {
			return _arrayColumnsNotKnown!=null && Array.IndexOf(_arrayColumnsNotKnown,column)>=0;
		}

		///<summary>For the property of a column that a row can be without: the value, or the error that says what is missing. Without it a window would show, compare or save an empty value that nobody
		///ever stored. nameOfRow: what the row is called, where that is a name the program gives (a preference). One comparison for every row of the database, which has all of its columns.</summary>
		protected T GetIfKnown<T>(T value,string column,string nameOfRow="") {
			if(_arrayColumnsNotKnown==null) {
				return value;
			}
			return GetIfKnownOfAnswer(value,column,nameOfRow);
		}

		///<summary>For the property of a column whose text came as a mask: always the error.</summary>
		private protected T ThrowNotKnown<T>(string column) {
			ColumnNotKnownException.NoteReader(GetType().Name+"."+column);
			throw new ColumnNotKnownException(GetType().Name,column,"");
		}

		///<summary>What was typed or set since is known (Api.Rows.ApiLeftOut.IsNotKnown).</summary>
		private T GetIfKnownOfAnswer<T>(T value,string column,string nameOfRow) {
			if(IsColumnNotKnown(column) && (EqualityComparer<T>.Default.Equals(value,default(T)) || (value is string text && text==""))) {
				ColumnNotKnownException.NoteReader(GetType().Name+"."+column);
				throw new ColumnNotKnownException(GetType().Name,column,nameOfRow);
			}
			return value;
		}

		///<summary>For a copy made column by column: what the other row came without is not known here either.</summary>
		public void TakeColumnsNotKnown(TableBase row) {
			_arrayColumnsNotKnown=row._arrayColumnsNotKnown;
		}

		///<summary>These columns are not known here when the other row came without them: whatever stands here is not the other row's.</summary>
		internal void SetNotKnownAs(TableBase row,params string[] arrayColumns) {
			string[] arrayNotKnown=arrayColumns.Where(x => Api.Rows.ApiLeftOut.IsNotKnown(row,x)).ToArray();
			if(arrayNotKnown.Length==0) {
				return;
			}
			foreach(System.Reflection.FieldInfo fieldInfo in arrayNotKnown.Select(x => TableColumns.GetField(GetType(),x))) {
				fieldInfo.SetValue(this,fieldInfo.FieldType==typeof(string) ? "" : Activator.CreateInstance(fieldInfo.FieldType));
			}
			SetColumnsNotKnown((_arrayColumnsNotKnown??new string[0]).Union(arrayNotKnown).ToArray());
		}

		internal void SetColumnsNotKnown(string[] arrayColumns) {
			_arrayColumnsNotKnown=arrayColumns.Length==0 ? null : arrayColumns;
		}

		///<summary>One more. The array of the others stays as it is: a copy of the row has the same one.</summary>
		internal void AddColumnNotKnown(string column) {
			if(!IsColumnNotKnown(column)) {
				_arrayColumnsNotKnown=_arrayColumnsNotKnown==null ? new[] { column } : new List<string>(_arrayColumnsNotKnown) { column }.ToArray();
			}
		}

		///<summary>These came by another way since, also those that are empty. The array of the others stays as it is: the row this one is a copy of has the same one.</summary>
		internal void SetColumnsKnown(params string[] arrayColumns) {
			if(_arrayColumnsNotKnown!=null) {
				SetColumnsNotKnown(Array.FindAll(_arrayColumnsNotKnown,x => Array.IndexOf(arrayColumns,x)<0));
			}
		}

		private static int _maxAllowedPacket=0;
		///<summary>We cannot make the returned value too large, because we want to allow the server to process information from the previous packet while
		///downloading the next packet in parallel.</summary>
		public static int MaxAllowedPacketCount {
			get {
				if(_maxAllowedPacket > 0) {
					//This value is not expected to change often.  Return cached value to prevent running a query below for MySQL (most of our customers).
					return _maxAllowedPacket;
				}
				int kilobyte=1024;//1KB
				int megabyte=kilobyte*kilobyte;//1MB
				int retVal=megabyte;
				if(DataConnection.DBtype==DatabaseType.MySql) {
					retVal=MiscData.GetMaxAllowedPacket()-8*kilobyte;//Minus 8KB to allow for MySQL header information. Ex see PrefL.CopyFromHereToUpdateFiles()
				}
				else {//oracle
					//There may not be a packet size maximum.  If there is, then it is not documented very well.
					//Since we currently have no customers using Oracle, we can make a reasonable guess for now and change it later if needed.
					retVal=megabyte;
				}
				_maxAllowedPacket=Math.Min(Math.Max(retVal,8*kilobyte),megabyte);//Minimum of 8K (for network packet headers), maximum of 1MB for parallel.
				return _maxAllowedPacket;
			}
		}

	}
}

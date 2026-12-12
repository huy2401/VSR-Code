/*
 0. Bổ xung các biến khoa phòng/chuyển phòng
 1. Gọi hàm trong jqGrid, hỗ trợ phân trang
 2. Đổi mầu/setIcon cho 1 row or cell
 3. Edit/Delete/Add/Custom Button on row
 4. Validate focus vào control bị lỗi-->danh sách container="divMain,divSub,..."
 5. Thông báo -->auto collapsed
 6. Custom Toolbar,
 7. lookup-->tự động set dữ liệu vào control
 8. Tăng code sql lên 20
 9. Các chức năng quản trị
 */

// Browser Window Size and Position
// copyright Stephen Chapman, 3rd Jan 2005, 8th Dec 2005
// you may copy these functions but please keep the copyright notice as well
var findClosest = function(el, fn) {
	//console.log('findClosest='+el.id+' help='+$(el).attr("help"));
    return el && (fn(el) ? el : findClosest(el.parentNode, fn));
};

CommonUtil={
		guid:function() {
		  	  function s4() {
		  	    return Math.floor((1 + Math.random()) * 0x10000)
		  	      .toString(16)
		  	      .substring(1);
		  	  }
		  	  return s4() + s4() + s4() + s4() +  s4() + s4() + s4() + s4();
		 },
		disableDebug: function() {
			console.log('disableDebug');
			console.log('menubar='+JSON.stringify(window.menubar));
			if(window.menubar.visiable==true||window.toolbar.visiable==true) {
				
				//window.location.href=="login/login.jsp";
				//return false;
			}
			$(document).bind("contextmenu",function(e){
			    //return false;
			    return true;
			});
			$(document).keydown(function(event){
			    if(event.keyCode==123){
			    return false;
			   }
			else if(event.ctrlKey && event.shiftKey && event.keyCode==73){        
			      return false;  //Prevent from ctrl+shift+i
			   }
			});
		},
		initHelp: function(def_hlp) {
			Mousetrap.bind(['f2'], function(e) {
		        //console.log('mousetrap f2');
		        var $focused = $(':focus');
		        var $focused_id=$focused.attr("id");
		        var _$help=findClosest($focused[0], function(el) {
		            return ($(el).attr("help") != undefined);
		        });
		        
		        //console.log('mousetrap f2 1$help='+_$help.help);
		        var $help=$(_$help);
		        if(_$help==undefined) {
		        	$help = $("div.tab.active");//.find("*[help]:first")
		        }
		        console.log('mousetrap f2 1$help='+$help.attr("help")+' of '+$focused.attr("id"));
		        var _help=$help.attr("help");
		        if(!_help) {
		        	console.log('initHelp not found FOCUSED HELP=');
		        	$help=$("body *[help]:first");
		        	_help=$help.attr("help");
		        }
		        if(_help) {
		        	console.log('mousetrap f2 xxx $help='+_help);
		        	window.open('../help/help.jsp?func='+_help,'_blank');
		        }
		        else {
		        	window.open('../help/help.jsp?func='+def_hlp,'_blank');
		        	console.log('mousetrap f2 not found $help');
		        }
		        return false;
		    },undefined,true);
		},

decode: function(info) {
	var aesUtil = new AesUtil();
	var decrypt = aesUtil.decrypt(info);
	return JSON.parse(decrypt);
},
encode: function(info) {
	var aesUtil = new AesUtil();
	var encrypt = aesUtil.encrypt(info);
	return encrypt;
},
	fromHex: function (hex){
		var str;
	  try{
	    str = decodeURIComponent(hex.replace(/(..)/g,'%$1'));
	  }
	  catch(e){
	    str = hex;
	    console.log('invalid hex input: ' + hex);
	  }
	  return str;
	},

	toHex:	function (str){
		var hex;
	  try{
	    hex = unescape(encodeURIComponent(str))
	    .split('').map(function(v){
	      return v.charCodeAt(0).toString(16);
	    }).join('');
	  }
	  catch(e){
	    hex = str;
	    console.log('invalid text input: ' + str);
	  }
	  return hex;
	},
	replaceParam: function (_sql,_par_ar,_dbType) {
		//console.log('CommonUtil.replaceParam: ' + _sql);
		var r_sql=""+_sql;
		for(var i1=0;i1<_par_ar.length;i1++) {
			var _par=_par_ar[i1];
			//console.log('CommonUtil.replaceParam: _par.type=' + _par.type+' _par.value=' + _par.value);
			if(_dbType=="ORACLE" && _par.type=="Date") {
				//console.log('CommonUtil.replaceParam: 1');
				r_sql=r_sql.replaceAll("$P{"+_par.name+"}","to_date('"+_par.value+"','dd/MM/yyyy hh24:mi:ss')");
			}
			else if(_par.type=="String") {
				//console.log('CommonUtil.replaceParam: 2');
				r_sql=r_sql.replaceAll("$P{"+_par.name+"}","'"+_par.value+"'");
			}
			else {
				//console.log('CommonUtil.replaceParam: 3');
				r_sql=r_sql.replaceAll("$P{"+_par.name+"}",_par.value);
			}
		}
		return r_sql;
	},
openReport: function (_ctn,_code,_type,_par_ar) {
	var par_data=JSON.stringify(_par_ar);
	var par_str=window.btoa(unescape(encodeURIComponent(par_data))); 
	//var _url="../report/parameter/ParamBuilder?code="+ _code+"&filetype="+_type+"&calltype=ajax&reporttype=JasperReport&reportParam="+ par_str;
	var _url="../report/directReport.jsp?code="+ _code+"&filetype="+_type+"&calltype=ajax&reporttype=JasperReport&reportParam="+ par_str;
	
	//code=NGT039_HOADONDCT_A4&filetype=pdf&calltype=ajax&reporttype=JasperReport&reportParam=W3sibmFtZSI6InBoaWV1dGh1aWQiLCJ0eXBlIjoiU3RyaW5nIiwidmFsdWUiOiI1NTIifV0=
	console.log('openReport._url='+_url);
	if(_ctn=='window') {
		window.open(_url);
	}
	else {
		document.getElementById(_ctn).src = _url;
	}
},
printPdf : function (url) {
	  var iframe = this._printIframe;
	  if (!this._printIframe) {
	    iframe = this._printIframe = document.createElement('iframe');
	    document.body.appendChild(iframe);

	    iframe.style.display = 'none';
	    iframe.onload = function() {
	      setTimeout(function() {
	        iframe.focus();
	        iframe.contentWindow.print();
	      }, 1);
	    };
	  }

	  iframe.src = url;
	},
openReportGet: function (_ctn,_code,_type,_par_ar) {
	var par_data=JSON.stringify(_par_ar);
	var par_str=window.btoa(unescape(encodeURIComponent(par_data))); 
	var _url="../report/directReport.jsp?code="+ _code+"&filetype="+_type+"&reportParam="+ par_str;
	console.log('openReport._url='+_url);
	if(_ctn=='window') {
		window.open(_url);
	}
	else {
		document.getElementById(_ctn).src = _url;
	}
},
printReport: function (_ctn,_code,_type,_par_ar) {
	var isprint = 0;
	var par_data=JSON.stringify(_par_ar);
	var par_str=window.btoa(unescape(encodeURIComponent(par_data))); 
	var _url="../report/directReport.jsp?code="+ _code+"&filetype="+_type+"&reportParam="+ par_str;
	console.log('openReport._url='+_url);
	
	if(CommonUtil.fileURL) {
		console.log('revokeObjectURL='+CommonUtil.fileURL);
		    URL.revokeObjectURL(CommonUtil.fileURL);
	    }
	else {
		console.log('NOT revokeObjectURL');
	}
	
	 $.ajax({
	      url: _url,
	      type: "GET",
	      dataType: 'binary',
	      success: function(result) {
	    	//called when successful
		       var fileURL = URL.createObjectURL(result);
		       CommonUtil.fileURL=fileURL;
		       var iframe=document.getElementById('ifrPrint')
		       if(!iframe){
		    	   iframe=document.createElement('iframe');
		    	   iframe.id='ifrPrint';
		    	   document.body.appendChild(iframe);
		       }
		       iframe.style.display = 'none';
			   iframe.onload = function() {
				      setTimeout(function() {
				        iframe.focus();
				        iframe.contentWindow.print();
				      }, 1);
			   };
			   iframe.src = fileURL;
	      }
	    });
	   
	
},
openReportPost: function (_ctn,_code,_type,_par_ar) {
	var par_data=JSON.stringify(_par_ar);
	//console.log('openReport _code='+_code+' _par_ar='+par_data);
	var par_str=window.btoa(unescape(encodeURIComponent(par_data))); 
	CommonUtil.postForm("../report/directReport.jsp",{code:_code,filetype:_type,reportParam: par_str},"POST","_blank");
},
postForm: function (path, params, method,target) {
// console.log('xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxpostForm1');
method = method || "post"; // Set method to post by default if not specified.

// The rest of this code assumes you are not using a library.
// It can be made less wordy if you use one.
var form = document.createElement("form");
form.setAttribute("method", method);
form.setAttribute("action", path);
//form.target="ifmViewPdf";
form.target=target;
for(var key in params) {
    if(params.hasOwnProperty(key)) {
        var hiddenField = document.createElement("input");
        hiddenField.setAttribute("type", "hidden");
        hiddenField.setAttribute("name", key);
        hiddenField.setAttribute("value", params[key]);

        form.appendChild(hiddenField);
     }
}

document.body.appendChild(form);
form.submit();
// console.log('xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxpostForm2');
},
loadAsync: function (_src,_cb){
	var d1 = new $.Deferred();
	var sc = document.createElement('script');
    
    if(_cb !== null){
    	sc.async = true;
    	sc.type = "text/javascript";	
    	sc.src = _src;
        if (sc.readyState) { // IE, incl. IE9
        	sc.onreadystatechange = function() {
                if (sc.readyState == "loaded" || sc.readyState == "complete") {
                	sc.onreadystatechange = null;
                	d1.resolve();
                }
            };
        } else {
        	sc.onload = function() { // Other browsers
        		d1.resolve();
            };
        }
    }
    else {
    	sc.async = false;
    	sc.type = "text/javascript";	
    	sc.src = _src;
    	d1.resolve();
    }
    var s = document.getElementsByTagName('script')[0]; 
    s.parentNode.insertBefore(sc, s);
    $.when(d1).then(function() {
        if(_cb !== null) _cb();
    });
    
},
toWord:function (s){
	// American Numbering System
	var th = ['','nghìn','triệu','tỷ','nghìn tỷ'];
	// uncomment this line for English Number System
	// var th = ['','thousand','million','milliard','billion'];

	var dg = ['không','một','hai','ba','bốn','năm','sáu','bảy','tám','chín']; 
	var tn = ['mười','mười một','mười hai','mười ba','mười bốn','mười lăm','mười sáu','mười bảy','mười tám','mười chín']; 
	var tw = ['hai mươi','ba mươi','bốn mươi','năm mươi','sáu mươi','bảy mươi','tám mươi','chín mươi'];
	s = s.replace(/[\, ]/g,''); 
	if (s != parseFloat(s)) return 'not a number'; 
	var x = s.indexOf('.'); if (x == -1) x = s.length; 
	if (x > 15) return 'too big'; var n = s.split(''); 
	var str = ''; var sk = 0; 
	for (var i=0; i < x; i++) {
		if ((x-i)%3==2) {
			if (n[i] == '1') {
				str += tn[Number(n[i+1])] + ' ';
				i++; 
				sk=1;
			}
			else if (n[i] == '0') {
				if(n[i+1]!='0') {
					str += 'linh '+dg[n[i+1]]+' '; 
				}
				i++; 
				sk=1;
			}
			else if (n[i]==2 && n[i+1]==5) {
				str += tw[n[i]-2] + ' lăm ';
				i++; 
				sk=1;
			}
			else if (n[i]!=0) {
				if(n[i+1]==1) {
					str += tw[n[i]-2] + ' mốt ';
					i++;
				}
				else {
					str += tw[n[i]-2] + ' ';
				}
				sk=1;
			}
		} 
		else {//if (n[i]!=0) 
			if(n[i]=='0' && ((x-i)%3==1))
				str+='';
			else {
				if((x-i)%3==0 && n[i]=='0' && n[i+1]=='0' && n[i+2]=='0') {
					str+='';
				}
				else {
					str += dg[n[i]] +' '; 
					if ((x-i)%3==0) str += 'trăm ';
				}
			}
			sk=1;
		} 
		if ((x-i)%3==1) {
			if (sk) str += th[(x-i-1)/3] + ' ';
			sk=0;
		}
	} 
	if (x != s.length) {
		var y = s.length; 
		str += 'phẩy '; 
		for (var i=x+1; i<y; i++) str += dg[n[i]] +' ';
	} 
	return str.replace(/\s+/g,' ');
}
};
var openReport=CommonUtil.openReport;
var loadAsync=CommonUtil.loadAsync;


function replaceAll (str,token, newToken ) {
    var _token;
    var i = -1;
    var strData=str;
    if(strData==null||typeof strData=='undefined') return "";
    if ( typeof token === "string" ) {
        while((i = strData.indexOf(token, i >= 0 ? i + newToken.length : 0) ) !== -1) {
        	strData = strData.substring( 0, i ) + newToken + strData.substring( i + token.length );
        }
    }
    return strData;
};

String.prototype.replaceAll = function(token, newToken, ignoreCase ) {
    var _token;
    var str = this + "";
    var i = -1;

    if ( typeof token === "string" ) {

        if ( ignoreCase ) {

            _token = token.toLowerCase();

            while( (
                i = str.indexOf(token, i >= 0 ? i + newToken.length : 0) ) !== -1 ) {
                str = str.substring( 0, i ) + newToken + str.substring( i + token.length );
            }

        } else {
            return this.split( token ).join( newToken );
        }

    }
return str;
};

function decode(data, value, revalue) {
    if (data == value) return revalue;
    else return data;
}
function setSelectValue(ddlID, value, change) {
    var ddl = document.getElementById(ddlID);
    for (var i = 0; i < ddl.options.length; i++) {
        if (ddl.options[i].value == value) {
            if (ddl.selectedIndex != i) {
                ddl.selectedIndex = i;
                if (change) {
               	 ddl.onchange();
                    
                }
            }
            //ddl.options[i].selected=true;
            break;
        }
    }
}
function getValueById(id) {
    return document.getElementById(id).value;
}

function setValueById(id, value) {
    document.getElementById(id).value = value;
}

function setInnerById(id, value) {
    document.getElementById(id).innerHTML = value;
}

function getInnerById(id, value) {
    return document.getElementById(id).innerHTML;
}


function setFocusById(id) {
    document.getElementById(id).focus();
}

String.formatData = function(text,arData)
{
	//usage: var s=String.format( "two tokens swapped, two args ({1},{0})<br />",["abc","123"]);
    //check if there are two arguments in the arguments list
    if (arData==null || arData.length==0 )
    {
        //if there are not 2 or more arguments there's nothing to replace
        //just return the original text
        return text;
    }
    //decrement to move to the second argument in the array
    var tokenCount = arData.length;
    for( var token = 0; token < tokenCount; token++ )
    {
        //iterate through the tokens and replace their placeholders from the original text in order
        text = text.replace(new RegExp( "\\{" + token + "\\}", "gi" ),arData[token] );
    }
    return text;
};
String.format = function(text)
{
	//usage: var s=String.format( "two tokens swapped, two args ({1},{0})<br />", "arg1", "arg2" );
    //check if there are two arguments in the arguments list
    if ( arguments.length <= 1 )
    {
        //if there are not 2 or more arguments there's nothing to replace
        //just return the original text
        return text;
    }
    //decrement to move to the second argument in the array
    var tokenCount = arguments.length - 2;
    for( var token = 0; token <= tokenCount; token++ )
    {
        //iterate through the tokens and replace their placeholders from the original text in order
        text = text.replace(new RegExp( "\\{" + token + "\\}", "gi" ),arguments[ token + 1 ] );
    }
    return text;
};
String.formatObject = function(text,obj)
{
	for(var itm in obj) {
		text = text.replace(new RegExp("\\{" + itm + "\\}", 'g'),obj[itm]);
     }
    return text;
};
/**
 * Number.prototype.format(n, x, s, c)
 * 
 * @param integer n: length of decimal
 * @param integer x: length of whole part
 * @param mixed   s: sections delimiter
 * @param mixed   c: decimal delimiter
 */
Number.prototype.format = function(n, x, s, c) {
    var re = '\\d(?=(\\d{' + (x || 3) + '})+' + (n > 0 ? '\\D' : '$') + ')',
        num = this.toFixed(Math.max(0, ~~n));
    
    return (c ? num.replace('.', c) : num).replace(new RegExp(re, 'g'), '$&' + (s || ','));
};

String.prototype.unmask = function() {
	return this.replace(/\D/g,'');
}

function currencyFormat(numbervalue) {	
	try {
		return parseInt(numbervalue).format(0,3,'.');
	}
	catch(e) {		
		return numbervalue;
	}
}

function currencyUnFormat(strNumber) {
	return strNumber.unmask();
}

function formatNumber (number, decimals, dec_point, thousands_sep) {
    // Formats a number with grouped thousands  
    // 
    // version: 1109.2015
    // discuss at: http://phpjs.org/functions/number_format    // +   original by: Jonas Raoni Soares Silva (http://www.jsfromhell.com)
    // +   improved by: Kevin van Zonneveld (http://kevin.vanzonneveld.net)
    // +     bugfix by: Michael White (http://getsprink.com)
    // +     bugfix by: Benjamin Lupton
    // +     bugfix by: Allan Jensen (http://www.winternet.no)    // +    revised by: Jonas Raoni Soares Silva (http://www.jsfromhell.com)
    // +     bugfix by: Howard Yeend
    // +    revised by: Luke Smith (http://lucassmith.name)
    // +     bugfix by: Diogo Resende
    // +     bugfix by: Rival    // +      input by: Kheang Hok Chin (http://www.distantia.ca/)
    // +   improved by: davook
    // +   improved by: Brett Zamir (http://brett-zamir.me)
    // +      input by: Jay Klehr
    // +   improved by: Brett Zamir (http://brett-zamir.me)    // +      input by: Amir Habibi (http://www.residence-mixte.com/)
    // +     bugfix by: Brett Zamir (http://brett-zamir.me)
    // +   improved by: Theriault
    // +      input by: Amirouche
    // +   improved by: Kevin van Zonneveld (http://kevin.vanzonneveld.net)    // *     example 1: number_format(1234.56);
    // *     returns 1: '1,235'
    // *     example 2: number_format(1234.56, 2, ',', ' ');
    // *     returns 2: '1 234,56'
    // *     example 3: number_format(1234.5678, 2, '.', '');    // *     returns 3: '1234.57'
    // *     example 4: number_format(67, 2, ',', '.');
    // *     returns 4: '67,00'
    // *     example 5: number_format(1000);
    // *     returns 5: '1,000'    // *     example 6: number_format(67.311, 2);
    // *     returns 6: '67.31'
    // *     example 7: number_format(1000.55, 1);
    // *     returns 7: '1,000.6'
    // *     example 8: number_format(67000, 5, ',', '.');    // *     returns 8: '67.000,00000'
    // *     example 9: number_format(0.9, 0);
    // *     returns 9: '1'
    // *    example 10: number_format('1.20', 2);
    // *    returns 10: '1.20'    // *    example 11: number_format('1.20', 4);
    // *    returns 11: '1.2000'
    // *    example 12: number_format('1.2000', 3);
    // *    returns 12: '1.200'
    // *    example 13: number_format('1 000,50', 2, '.', ' ');    // *    returns 13: '100 050.00'
    // Strip all characters but numerical ones.
    number = (number + '').replace(/[^0-9+\-Ee.]/g, '');
    var n = !isFinite(+number) ? 0 : +number,
        prec = !isFinite(+decimals) ? 0 : Math.abs(decimals),        sep = (typeof thousands_sep === 'undefined') ? ',' : thousands_sep,
        dec = (typeof dec_point === 'undefined') ? '.' : dec_point,
        s = '',
        toFixedFix = function (n, prec) {
            var k = Math.pow(10, prec);            return '' + Math.round(n * k) / k;
        };
    // Fix for IE parseFloat(0.55).toFixed(0) = 0;
    s = (prec ? toFixedFix(n, prec) : '' + Math.round(n)).split('.');
    if (s[0].length > 3) {        s[0] = s[0].replace(/\B(?=(?:\d{3})+(?!\d))/g, sep);
    }
    if ((s[1] || '').length < prec) {
        s[1] = s[1] || '';
        s[1] += new Array(prec - s[1].length + 1).join('0');    }
    return s.join(dec);
}

var QueryString = function () {
	  // This function is anonymous, is executed immediately and 
	  // the return value is assigned to QueryString!
	  var query_string = {};
	 
	  var query = window.location.search.substring(1);
	  
	  var vars = query.split("&");
	  for (var i=0;i<vars.length;i++) {
	    var pair = vars[i].split("=");
	    	// If first entry with this name
	    if (typeof query_string[pair[0]] === "undefined") {
	      query_string[pair[0]] = pair[1];
	    	// If second entry with this name
	    } else if (typeof query_string[pair[0]] === "string") {
	      var arr = [ query_string[pair[0]], pair[1] ];
	      query_string[pair[0]] = arr;
	    	// If third or later entry with this name
	    } else {
	      query_string[pair[0]].push(pair[1]);
	    }
	  } 
	    return query_string;
	} ();
	 
	var subQueryString = function (urlid, divid) {
		  // This function is anonymous, is executed immediately and 
		  // the return value is assigned to QueryString!
		  var query_string = {};		 
		  if (typeof urlid === "undefined")
			  return '';
		  
		  var p = document.querySelector("#" + divid );//'contentdivctr_subs_group1_1');		  
		  var query = null;
		  if ( (p == null) || (p.querySelector('#' + urlid) == null) )
		  {
			  query = document.querySelector('#' + urlid).value;
		  }
		  else
			  query = p.querySelector('#' + urlid).value;
		 
		  var vars = query.split("&");
		  for (var i=0;i<vars.length;i++) {
		    var pair = vars[i].split("=");
		    	// If first entry with this name
		    if (typeof query_string[pair[0]] === "undefined") {
		      query_string[pair[0]] = pair[1];
		    	// If second entry with this name
		    } else if (typeof query_string[pair[0]] === "string") {
		      var arr = [ query_string[pair[0]], pair[1] ];
		      query_string[pair[0]] = arr;
		    	// If third or later entry with this name
		    } else {
		      query_string[pair[0]].push(pair[1]);
		    }
		  } 
		    return query_string;
		} ;
		  
//Lay gia tri bien query control cua 1 URL string: vidu: QueryString.id	
function getSubString(urlstr, control) {
	 var query_string = {};
	 var idx = urlstr.indexOf(control);	
	 if (idx >=0)
	 {
		var query = urlstr.substring(idx);
		var vars = query.split("&");
		for (var i=0;i<vars.length;i++) {
		    var pair = vars[i].split("=");
			// If first entry with this name
			if (typeof query_string[pair[0]] === "undefined") {
			  query_string[pair[0]] = pair[1];
				// If second entry with this name
			} else if (typeof query_string[pair[0]] === "string") {
			  var arr = [ query_string[pair[0]], pair[1] ];
			  query_string[pair[0]] = arr;
				// If third or later entry with this name
			    } else {
			      query_string[pair[0]].push(pair[1]);
			    }
		} 
	    return query_string;
	 }
	 return query_string;
}

function openForm(url,width,height,func)
{	
	form=window.open(url, '_blank', 'toolbar=no,location=no,scrollbars=yes,directories=0,status=yes,menubar=no,resizable=yes, copyhistory=no, width='+width+', height='+height+',left=50,top=50');
	form.callbackHandler=func;
	return form;
}

function getDateVNFormated(_pdate,_isFullDate){
	var rdate ;
	if(_pdate == null || _pdate === undefined || _pdate === ''){
		rdate = new Date();		
	}else{
		rdate = _pdate;
	}		
	var datetime = group00(rdate.getDate()) 
	    + "/" + group00((rdate.getMonth()+1)) 
	    + "/" + rdate.getFullYear(); 	    
	    if(_isFullDate != null && _isFullDate === undefined && _isFullDate){
	    	datetime += " "+ group00(rdate.getHours()) + ":" 
		    + group00(rdate.getMinutes()) + ":" 
		    + group00(rdate.getSeconds());
	    }	    
	return datetime;
}
function group00(s)
{
    s = s + '';
    if (s.length === 1) s = '0'+s;
    return s;
}
function bindTextBox_OnKeyPress(srcId,dstId,minLen,_sql,_par, attrs) {
	$("#"+srcId).on("keypress",function(e){
		var keycode = (e.keyCode ? e.keyCode : e.which);			
        if (keycode == '13') {
        	var _code=$(this).val();
			if (_code.length >= minLen) {    				
				if($("#"+dstId).is("select")) {
					var sql_par=RSUtil_buildParam("",[_code]);
					if(_par!=undefined && _par.length>0) {
						sql_par=RSUtil_addParam(sql_par,"P",_par);    						
					}
					else if (srcId == "txtMA_CHIPHI") {
						var ma_khoa = $('#cboMA_KHOA_YL').val();    						
						var loai_cp= $("#cboLOAI_CHIPHI").val();
						sql_par=RSUtil_addParam(sql_par,"P",[ma_khoa]);
						_sql = _sqlCP[loai_cp];
    				}
					if (attrs) {     						
						var data_ar = jsonrpc.AjaxJson.ajaxExecuteQueryO(_sql,sql_par);    					
    					var rows=JSON.parse(data_ar);        					
    					var cbx = document.getElementById(dstId);
    					cbx.options.length = 0;
						$.each(rows, function(idx, row) {								
							cbx.options[idx] = new Option();
							cbx.options[idx].value = row[Object.keys(row)[0]];
							cbx.options[idx].text = row[Object.keys(row)[1]];
							$.each(attrs, function(i, attr){
								if ( row[attr[1]] != null)
									cbx.options[idx].setAttribute(attr[0], row[attr[1]]);
							});								
						});
					}
					else {    						
						getComboTag(dstId,_sql,sql_par,"","");
						//getComboTag(dstId,_sql,sql_par,""+_code,"","");
					}
				}    				
				else {
					var _name = jsonrpc.AjaxJson.getOneValue(_sql,RSUtil_buildParam("",[_code]));
					//$("#"+dstId).val(_name);	
					if (_name != 'null') {
						$("#"+dstId).val(_name);
					}
					else {
						$("#"+dstId).val();
					}
				}
		 	}
        }
	});
}
function getParameterByName(name, url) {
    if (!url) url = window.location.href;
    name = name.replace(/[\[\]]/g, "\\$&");
    var regex = new RegExp("[?&]" + name + "(=([^&#]*)|&|#|$)"),
        results = regex.exec(url);
    if (!results) return null;
    if (!results[2]) return '';
    return decodeURIComponent(results[2].replace(/\+/g, " "));
}
/*
yy = short year
yyyy = long year
M = month (1-12)
MM = month (01-12)
MMM = month abbreviation (Jan, Feb ... Dec)
MMMM = long month (January, February ... December)
d = day (1 - 31)
dd = day (01 - 31)
ddd = day of the week in words (Monday, Tuesday ... Sunday)
E = short day of the week in words (Mon, Tue ... Sun)
D - Ordinal day (1st, 2nd, 3rd, 21st, 22nd, 23rd, 31st, 4th...)
h = hour in am/pm (0-12)
hh = hour in am/pm (00-12)
H = hour in day (0-23)
HH = hour in day (00-23)
mm = minute
ss = second
SSS = milliseconds
a = AM/PM marker
p = a.m./p.m. marker

 var shortDateFormat = 'dd/MM/yyyy';
 var longDateFormat  = 'dd/MM/yyyy HH:mm:ss';
 */
var DateFormat = {};

(function($) {
  var daysInWeek          = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
  var shortDaysInWeek     = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
  var shortMonthsInYear   = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun',
                              'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
  var longMonthsInYear    = ['January', 'February', 'March', 'April', 'May', 'June',
                              'July', 'August', 'September', 'October', 'November', 'December'];
  var shortMonthsToNumber = { 'Jan': '01', 'Feb': '02', 'Mar': '03', 'Apr': '04', 'May': '05', 'Jun': '06',
                              'Jul': '07', 'Aug': '08', 'Sep': '09', 'Oct': '10', 'Nov': '11', 'Dec': '12' };

  var YYYYMMDD_MATCHER = /\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.?\d{0,3}[Z\-+]?(\d{2}:?\d{2})?/;

  $.format = (function() {
    function numberToLongDay(value) {
      // 0 to Sunday
      // 1 to Monday
      return daysInWeek[parseInt(value, 10)] || value;
    }

    function numberToShortDay(value) {
      // 0 to Sun
      // 1 to Mon
      return shortDaysInWeek[parseInt(value, 10)] || value;
    }

    function numberToShortMonth(value) {
      // 1 to Jan
      // 2 to Feb
      var monthArrayIndex = parseInt(value, 10) - 1;
      return shortMonthsInYear[monthArrayIndex] || value;
    }

    function numberToLongMonth(value) {
      // 1 to January
      // 2 to February
      var monthArrayIndex = parseInt(value, 10) - 1;
      return longMonthsInYear[monthArrayIndex] || value;
    }

    function shortMonthToNumber(value) {
      // Jan to 01
      // Feb to 02
      return shortMonthsToNumber[value] || value;
    }

    function parseTime(value) {
      // 10:54:50.546
      // => hour: 10, minute: 54, second: 50, millis: 546
      // 10:54:50
      // => hour: 10, minute: 54, second: 50, millis: ''
      var time = value,
          hour,
          minute,
          second,
          millis = '',
          delimited,
          timeArray;

      if(time.indexOf('.') !== -1) {
        delimited = time.split('.');
        // split time and milliseconds
        time   = delimited[0];
        millis = delimited[delimited.length - 1];
      }

      timeArray = time.split(':');

      if(timeArray.length === 3) {
        hour   = timeArray[0];
        minute = timeArray[1];
        // '20 GMT-0200 (BRST)'.replace(/\s.+/, '').replace(/[a-z]/gi, '');
        // => 20
        // '20Z'.replace(/\s.+/, '').replace(/[a-z]/gi, '');
        // => 20
        second = timeArray[2].replace(/\s.+/, '').replace(/[a-z]/gi, '');
        // '01:10:20 GMT-0200 (BRST)'.replace(/\s.+/, '').replace(/[a-z]/gi, '');
        // => 01:10:20
        // '01:10:20Z'.replace(/\s.+/, '').replace(/[a-z]/gi, '');
        // => 01:10:20
        time = time.replace(/\s.+/, '').replace(/[a-z]/gi, '');
        return {
          time:    time,
          hour:    hour,
          minute:  minute,
          second:  second,
          millis:  millis
        };
      }

      return { time : '', hour : '', minute : '', second : '', millis : '' };
    }


    function padding(value, length) {
      var paddingCount = length - String(value).length;
      for(var i = 0; i < paddingCount; i++) {
        value = '0' + value;
      }
      return value;
    }

    return {

      parseDate: function(value) {
        var values,
            subValues;

        var parsedDate = {
          date:       null,
          year:       null,
          month:      null,
          dayOfMonth: null,
          dayOfWeek:  null,
          time:       null
        };

        if(typeof value == 'number') {
          return this.parseDate(new Date(value));
        } else if(typeof value.getFullYear == 'function') {
          parsedDate.year       = String(value.getFullYear());
          // d = new Date(1900, 1, 1) // 1 for Feb instead of Jan.
          // => Thu Feb 01 1900 00:00:00
          parsedDate.month      = String(value.getMonth() + 1);
          parsedDate.dayOfMonth = String(value.getDate());
          parsedDate.time       = parseTime(value.toTimeString() + "." + value.getMilliseconds());
        } else if(value.search(YYYYMMDD_MATCHER) != -1) {
          /* 2009-04-19T16:11:05+02:00 || 2009-04-19T16:11:05Z */
          values = value.split(/[T\+-]/);
          parsedDate.year       = values[0];
          parsedDate.month      = values[1];
          parsedDate.dayOfMonth = values[2];
          parsedDate.time       = parseTime(values[3].split('.')[0]);
        } else {
          values = value.split(' ');
          if(values.length === 6 && isNaN(values[5])) {
            // values[5] == year
            /*
             * This change is necessary to make `Mon Apr 28 2014 05:30:00 GMT-0300` work
             * like `case 7`
             * otherwise it will be considered like `Wed Jan 13 10:43:41 CET 2010
             * Fixes: https://github.com/phstc/jquery-dateFormat/issues/64
             */
            values[values.length] = '()';
          }
          switch (values.length) {
            case 6:
              /* Wed Jan 13 10:43:41 CET 2010 */
              parsedDate.year       = values[5];
              parsedDate.month      = shortMonthToNumber(values[1]);
              parsedDate.dayOfMonth = values[2];
              parsedDate.time       = parseTime(values[3]);
              break;
            case 2:
              /* 2009-12-18 10:54:50.546 */
              subValues = values[0].split('-');
              parsedDate.year       = subValues[0];
              parsedDate.month      = subValues[1];
              parsedDate.dayOfMonth = subValues[2];
              parsedDate.time       = parseTime(values[1]);
              break;
            case 7:
              /* Tue Mar 01 2011 12:01:42 GMT-0800 (PST) */
            case 9:
              /* added by Larry, for Fri Apr 08 2011 00:00:00 GMT+0800 (China Standard Time) */
            case 10:
              /* added by Larry, for Fri Apr 08 2011 00:00:00 GMT+0200 (W. Europe Daylight Time) */
              parsedDate.year       = values[3];
              parsedDate.month      = shortMonthToNumber(values[1]);
              parsedDate.dayOfMonth = values[2];
              parsedDate.time       = parseTime(values[4]);
              break;
            case 1:
              /* added by Jonny, for 2012-02-07CET00:00:00 (Doctrine Entity -> Json Serializer) */
              subValues = values[0].split('');
              parsedDate.year       = subValues[0] + subValues[1] + subValues[2] + subValues[3];
              parsedDate.month      = subValues[5] + subValues[6];
              parsedDate.dayOfMonth = subValues[8] + subValues[9];
              parsedDate.time       = parseTime(subValues[13] + subValues[14] + subValues[15] + subValues[16] + subValues[17] + subValues[18] + subValues[19] + subValues[20]);
              break;
            default:
              return null;
          }
        }

        if(parsedDate.time) {
          parsedDate.date = new Date(parsedDate.year, parsedDate.month - 1, parsedDate.dayOfMonth, parsedDate.time.hour, parsedDate.time.minute, parsedDate.time.second, parsedDate.time.millis);
        } else {
          parsedDate.date = new Date(parsedDate.year, parsedDate.month - 1, parsedDate.dayOfMonth);
        }

        parsedDate.dayOfWeek = String(parsedDate.date.getDay());

        return parsedDate;
      },

      date : function(value, format) {
        try {
          var parsedDate = this.parseDate(value);

          if(parsedDate === null) {
            return value;
          }

          var year       = parsedDate.year,
              month      = parsedDate.month,
              dayOfMonth = parsedDate.dayOfMonth,
              dayOfWeek  = parsedDate.dayOfWeek,
              time       = parsedDate.time;
          var hour;

          var pattern      = '',
              retValue     = '',
              unparsedRest = '',
              inQuote      = false;

          /* Issue 1 - variable scope issue in format.date (Thanks jakemonO) */
          for(var i = 0; i < format.length; i++) {
            var currentPattern = format.charAt(i);
            // Look-Ahead Right (LALR)
            var nextRight      = format.charAt(i + 1);

            if (inQuote) {
              if (currentPattern == "'") {
                retValue += (pattern === '') ? "'" : pattern;
                pattern = '';
                inQuote = false;
              } else {
                pattern += currentPattern;
              }
              continue;
            }
            pattern += currentPattern;
            unparsedRest = '';
            switch (pattern) {
              case 'ddd':
                retValue += numberToLongDay(dayOfWeek);
                pattern = '';
                break;
              case 'dd':
                if(nextRight === 'd') {
                  break;
                }
                retValue += padding(dayOfMonth, 2);
                pattern = '';
                break;
              case 'd':
                if(nextRight === 'd') {
                  break;
                }
                retValue += parseInt(dayOfMonth, 10);
                pattern = '';
                break;
              case 'D':
                if(dayOfMonth == 1 || dayOfMonth == 21 || dayOfMonth == 31) {
                  dayOfMonth = parseInt(dayOfMonth, 10) + 'st';
                } else if(dayOfMonth == 2 || dayOfMonth == 22) {
                  dayOfMonth = parseInt(dayOfMonth, 10) + 'nd';
                } else if(dayOfMonth == 3 || dayOfMonth == 23) {
                  dayOfMonth = parseInt(dayOfMonth, 10) + 'rd';
                } else {
                  dayOfMonth = parseInt(dayOfMonth, 10) + 'th';
                }
                retValue += dayOfMonth;
                pattern = '';
                break;
              case 'MMMM':
                retValue += numberToLongMonth(month);
                pattern = '';
                break;
              case 'MMM':
                if(nextRight === 'M') {
                  break;
                }
                retValue += numberToShortMonth(month);
                pattern = '';
                break;
              case 'MM':
                if(nextRight === 'M') {
                  break;
                }
                retValue += padding(month, 2);
                pattern = '';
                break;
              case 'M':
                if(nextRight === 'M') {
                  break;
                }
                retValue += parseInt(month, 10);
                pattern = '';
                break;
              case 'y':
              case 'yyy':
                if(nextRight === 'y') {
                  break;
                }
                retValue += pattern;
                pattern = '';
                break;
              case 'yy':
                if(nextRight === 'y') {
                  break;
                }
                retValue += String(year).slice(-2);
                pattern = '';
                break;
              case 'yyyy':
                retValue += year;
                pattern = '';
                break;
              case 'HH':
                retValue += padding(time.hour, 2);
                pattern = '';
                break;
              case 'H':
                if(nextRight === 'H') {
                  break;
                }
                retValue += parseInt(time.hour, 10);
                pattern = '';
                break;
              case 'hh':
                /* time.hour is '00' as string == is used instead of === */
                hour = (parseInt(time.hour, 10) === 0 ? 12 : time.hour < 13 ? time.hour
                    : time.hour - 12);
                retValue += padding(hour, 2);
                pattern = '';
                break;
              case 'h':
                if(nextRight === 'h') {
                  break;
                }
                hour = (parseInt(time.hour, 10) === 0 ? 12 : time.hour < 13 ? time.hour
                    : time.hour - 12);
                retValue += parseInt(hour, 10);
                // Fixing issue https://github.com/phstc/jquery-dateFormat/issues/21
                // retValue = parseInt(retValue, 10);
                pattern = '';
                break;
              case 'mm':
                retValue += padding(time.minute, 2);
                pattern = '';
                break;
              case 'm':
                if(nextRight === 'm') {
                  break;
                }
                retValue += time.minute;
                pattern = '';
                break;
              case 'ss':
                /* ensure only seconds are added to the return string */
                retValue += padding(time.second.substring(0, 2), 2);
                pattern = '';
                break;
              case 's':
                if(nextRight === 's') {
                  break;
                }
                retValue += time.second;
                pattern = '';
                break;
              case 'S':
              case 'SS':
                if(nextRight === 'S') {
                  break;
                }
                retValue += pattern;
                pattern = '';
                break;
              case 'SSS':
                var sss = '000' + time.millis.substring(0, 3);
                retValue +=  sss.substring(sss.length - 3);
                pattern = '';
                break;
              case 'a':
                retValue += time.hour >= 12 ? 'PM' : 'AM';
                pattern = '';
                break;
              case 'p':
                retValue += time.hour >= 12 ? 'p.m.' : 'a.m.';
                pattern = '';
                break;
              case 'E':
                retValue += numberToShortDay(dayOfWeek);
                pattern = '';
                break;
              case "'":
                pattern = '';
                inQuote = true;
                break;
              default:
                retValue += currentPattern;
                pattern = '';
                break;
            }
          }
          retValue += unparsedRest;
          return retValue;
        } catch (e) {
          if(console && console.log) {
            console.log(e);
          }
          return value;
        }
      },
      /*
       * JavaScript Pretty Date
       * Copyright (c) 2011 John Resig (ejohn.org)
       * Licensed under the MIT and GPL licenses.
       *
       * Takes an ISO time and returns a string representing how long ago the date
       * represents
       *
       * ('2008-01-28T20:24:17Z') // => '2 hours ago'
       * ('2008-01-27T22:24:17Z') // => 'Yesterday'
       * ('2008-01-26T22:24:17Z') // => '2 days ago'
       * ('2008-01-14T22:24:17Z') // => '2 weeks ago'
       * ('2007-12-15T22:24:17Z') // => 'more than 5 weeks ago'
       *
       */
      prettyDate : function(time) {
        var date;
        var diff;
        var day_diff;

        if(typeof time === 'string' || typeof time === 'number') {
          date = new Date(time);
        }

        if(typeof time === 'object') {
          date = new Date(time.toString());
        }

        diff = (((new Date()).getTime() - date.getTime()) / 1000);

        day_diff = Math.floor(diff / 86400);

        if(isNaN(day_diff) || day_diff < 0) {
          return;
        }

        if(diff < 60) {
          return 'just now';
        } else if(diff < 120) {
          return '1 minute ago';
        } else if(diff < 3600) {
          return Math.floor(diff / 60) + ' minutes ago';
        } else if(diff < 7200) {
          return '1 hour ago';
        } else if(diff < 86400) {
          return Math.floor(diff / 3600) + ' hours ago';
        } else if(day_diff === 1) {
          return 'Yesterday';
        } else if(day_diff < 7) {
          return day_diff + ' days ago';
        } else if(day_diff < 31) {
          return Math.ceil(day_diff / 7) + ' weeks ago';
        } else if(day_diff >= 31) {
          return 'more than 5 weeks ago';
        }
      },
      toBrowserTimeZone : function(value, format) {
        return this.date(new Date(value), format || 'MM/dd/yyyy HH:mm:ss');
      }
    };
  }());
}(DateFormat));
Date.prototype.format = function (mask) {
	return DateFormat.format.date(this, mask);
};

Date.prototype.addDays = function(days) {
	  var dat = new Date(this.valueOf());
	  dat.setDate(dat.getDate() + days);
	  return dat;
	}

$.fn.extend({
    animateCss: function (animationName) {
        var animationEnd = 'webkitAnimationEnd mozAnimationEnd MSAnimationEnd oanimationend animationend';
        $(this).addClass('animated ' + animationName).one(animationEnd, function() {
            $(this).removeClass('animated ' + animationName);
        });
    },
    select2ValueSearch: function(_opt, template) {    	
    	var _template = template || "<span style='font-weight:bold; margin-right:10px;'>{id}</span> {text}";
    	var opt = {			
    			language: "vi",
    		    minimumInputLength: 1,
    		   matcher: function(search, opt) {
    			   var key=search.term.toUpperCase();    			   
    			   if (key=="" || opt.text.toUpperCase().indexOf(key)>=0 || opt.id.toUpperCase().indexOf(key)>=0) {    				 
    				   return opt;
    			   }
    			   return false;
    		    },
    		    templateResult: function(option,elm) {    		    	
    		    	if (option && option.id)    		    		
    		    		return _template.replaceAll("{id}",option.id).replaceAll("{text}",option.text);    		    	
    		    },		    
    		    templateSelection: function (option,elm) {    		    	
    		    	return _template.replaceAll("{id}",option.id).replaceAll("{text}",option.text);
    	        },
    		    dropdownCssClass: "bigdrop", 
    		    escapeMarkup: function (m) { return m; }
    		    
    		};
    	if (_opt) {
			opt = $.extend(true,{}, opt, _opt);
		}
    	$elm = $(this);
    	$elm.select2(opt);    
    	if ($elm.hasClass("custom-input")) {    		
    		$elm.next().addClass("custom-input");
    	}
    },
    select2LazyLoad: function(_opt,  strSQL, getParam, rowNum, mapItem, setAttr, template) {
    	var _template = template || "<b style='margin-right:8px;'>{id}</b> {text}";
    	
    	var opt = {			
    			language: "vi",
    			allowClear: true,
    			placeholder: "",
    		    minimumInputLength: 1,
    		    ajax: {
    		    	delay: 250,
    		    	url: jsonrpc.AjaxJson.serviceURL,
    		    	dataType: 'json',	       
    		        data: function (params) {		        	
    		        	var search_key = params.term || '';    		        	
    		        	search_key = replaceAll(search_key.trim().toUpperCase(),' ','%');
    		        	var sql_par= [];
    		        	var _strSQL = "";
    		        	if (strSQL && typeof strSQL == 'function') _strSQL=strSQL();    		        	
    		        	else if (strSQL && typeof strSQL == 'string') _strSQL=strSQL;    		        	
    		        	if (getParam && typeof getParam == 'function') sql_par=getParam();
    		        	else if (getParam && typeof getParam == 'object') sql_par=getParam;
    		    		sql_par.push({"name":"[0]","value":search_key});	
    		    		
    		    		_postdata= {
    		    			 	"func":"ajaxExecuteQueryPaging","fcode":jsonrpc.AjaxJson.fcode,
    		    			 	"uuid":jsonrpc.AjaxJson.uuid,
    		    			 	"params":[_strSQL],
    		    			 	"options":sql_par
    		    			 };		    		
    		    		return {postData:JSON.stringify(_postdata), page:params.page || 1, rows:rowNum};
    		          },
    		          processResults: function (data, params) {    		        	  
    		        	  params.page = params.page || 1;
    		        	  var rt = data.rows;
    		        	  if(mapItem && typeof mapItem == 'function') {
    		        		  rt = rt.map(mapItem);
	        			  }
    		        	  $sel = this.$element;
    		        	  $.each(rt,function(i,v) {
    		        		  if ($sel.find('[value="' + v.id +'"]').length==0) {
    		        			  $sel.append($('<option value="'+v.id+'">' + v.text +'</option>'));
    		        		  }
    		        	  })
    		        	  return {
    		        		  results:rt,
    			        	  pagination: {
    			                  more: params.page < data.total
    			                }
    			        	  };
    		          },
    		          cache:true
    		    },		    
    		    templateResult: function(option,elm) {    		    	
    		    	if (option && option.id)
    		    	{    		    		
    		    		return _template.replaceAll("{id}",option.id).replaceAll("{text}",option.text);
    		    	}	    		    	
    		    },		    
    		    templateSelection: function (option,elm) {
    		    	if (setAttr && typeof setAttr == 'function') {
		    			setAttr(option,elm);
		    		}
    		    	return _template.replaceAll("{id}",option.id).replaceAll("{text}",option.text);
    	        },
    		    dropdownCssClass: "bigdrop", // apply css that makes the dropdown taller
    		    escapeMarkup: function (m) { return m; }		    
    		};
    	if (_opt) {
			opt = $.extend(true,{}, opt, _opt);
		}    	
    	$elm = $(this);    	
    	$elm.select2(opt);    
    	if ($elm.hasClass("custom-input")) {    		
    		$elm.next().addClass("custom-input");
    	}
    },
    startSpin: function() {
    	$elm = $(this);
    	$class = $elm.attr('class');
    	$elm.attr('data-class',$class);
    	$elm.removeClass($class).addClass('fa fa-spinner fa-pulse fa-fw');
    },
    endSpin: function() {
    	$elm = $(this);
    	$class = $elm.attr('data-class');
    	$elm.removeAttr($class);
    	$elm.removeClass('fa fa-spinner fa-pulse fa-fw').addClass($class);
    }
});

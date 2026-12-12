/*
 * Chức năng: THƯ VIỆN CHỨC NĂNG HỖ TRỢ GIAO DIỆN
 * Phiên bản: 2.0
 * Ngày tạo: 01/01/2015		Người tạo: Nguyễn Công Thuận
 * -----------------------------------------------------
 * Ngày sửa: 10/04/2020		Người sửa: Nguyễn Công Thuận
 * Nội dung: Bổ sung các hàm 
 * -----------------------------------------------------
* Ngày sửa: 30/05/2020		Người sửa: Lương Thế Vinh
 * Nội dung: Check hàm tạo tree : item.hasOwnProperty('is_icon')
 */
var jqGrid_formater= [];
var dlgPopup;

function NewCssCal(pCtrl, pFormat, pScroller, pShowTime, pTimeMode, pShowSeconds) {
	console.log('pShowTime=0:'+pShowTime);
	var _timeFormat="HH:mm:ss";
	if(!pShowSeconds) {
		_timeFormat="HH:mm";
	}
	if(pShowTime) {
		console.log('NewCssCal=1');
		$('#'+pCtrl).datetimepicker({
			timeInput: pShowTime,
			showTime: pShowTime,
			dateFormat: "dd/mm/yy",
			timeFormat: _timeFormat,
			showHour: false,
			showMinute: false,
			showSecond: false
		});
		$('#'+pCtrl).datepicker("show");
	}
	else {
		console.log('NewCssCal=2 pScroller='+pScroller);
		if(pScroller=='month') {
			console.log('NewCssCal=3');
			$('#'+pCtrl).MonthPicker({ 
				//MinMonth: 5,
				//MaxMonth: 5, 
				//MonthFormat: 'm, yy',
				Button: false
			});
			$('#'+pCtrl).MonthPicker('Open');
		}
		else {
			console.log('NewCssCal=4');
			$('#'+pCtrl).datepicker({
				dateFormat: "dd/mm/yy"
			});
			$('#'+pCtrl).datepicker("show");
		}
	}
	
	//$('.ui-datepicker-div').css('zIndex', 10099);
}


Element.prototype.getElementWidth = function() {
	   if (typeof this.clip !== "undefined") {
	      return this.clip.width;
	   } else {
	      if (this.style.pixelWidth) {
	         return this.style.pixelWidth;
	      } else {
	         return this.offsetWidth;
	      }
	   }
	};
/**/
	
	$.sleep=function (milliseconds){
		var start = new Date().getTime();
	
		var timer = true;
		while (timer) {
			if ((new Date().getTime() - start)> milliseconds) {
				timer = false;
			}
		}
	}
	$.waitUntil=function (isready, success, error, count, interval){
		console.log('waitUntil count='+count); 
	    if (count === undefined) {
	        count = 300;
	    }
	    if (interval === undefined) {
	        interval = 20;
	    }
	    if (isready()) {
	        success();
	        return;
	    }
	    // The call back isn't ready. We need to wait for it
	    $.sleep(interval);
	    if (!count) {
            // We have run out of retries
            if (error !== undefined) {
                error();
            }
        } else {
            // Try again
        	$.waitUntil(isready, success, error, count -1, interval);
        }
	    
	    /*
	    setTimeout(function(){
	        if (!count) {
	            // We have run out of retries
	            if (error !== undefined) {
	                error();
	            }
	        } else {
	            // Try again
	            $.waitUntil(isready, success, error, count -1, interval);
	        }
	    }, interval);
	    */
	}	
//--------- ButtonUtil --------------------------------------------------------------------------------------
	$.fn.bindOnce = function( event, callback,_waitTime) {
		console.log('bind '+event);
	    var element = $( this[ 0 ] ),
	        defer = element.data( "bind_once_defer_" + event );
	 
	    if ( !defer ) {
	        defer = $.Deferred();
	        function deferCallback() {
	        	console.log('unbind '+event);
	            element.unbind( event, deferCallback );
	            defer.resolveWith( this, arguments );
	        }
	        element.bind( event, deferCallback )
	        element.data( "bind_once_defer_" + event , defer );
	    }
	    defer.done( callback ).then(function(){
	    	//console.log('callback done!');
	    	element.data( "bind_once_defer_" + event ,false);
	    	//var milliseconds=10000;
	    	if(!_waitTime) _waitTime=10000;
	    	console.log('delay '+event +' _waitTime='+_waitTime);
	    	setTimeout(function( ){
	    		$(element).bindOnce(event,callback,_waitTime);
	    	}, _waitTime);
	    });
	    
	    //return defer.done( callback ).promise();
	};
	
	var ButtonUtil={
	bindClick:function (btnId,_func) {
		$('#'+btnId).off();
		$('#'+btnId).on("click",function(evt){
			var $btn = $(this);
		    if ($btn.data('flag') === true) {
		      // Previously submitted - don't submit again
		      e.preventDefault();
		      
		    } else {
		      // Mark it so that the next submit can be ignored
		    	$btn.data('flag', true);
		    	$.done(_func(evt)).then();
		    }
		});
	}	
}

//--------- EventUtil --------------------------------------------------------------------------------------
var EventUtil={
	eventPool:{},
	varPool:{},
	getVar:function (varName) {
		return this.varPool[varName];
	},
	setVar:function (varName,varObj) {
		this.varPool[varName]=varObj;
	},
	
	getEvent:function (evName) {
		console.log('getEvent '+evName);
		return this.eventPool[evName];
	},
	setEvent:function (evName,evFunc) {
		console.log('setEvent '+evName+ (typeof evFunc));
		this.eventPool[evName]=evFunc;
	},
	raiseEvent:function (evName,evObj) {
		console.log('setEvent '+evName+ (typeof evFunc));
		var evFunc=this.eventPool[evName];
		if(typeof evFunc==='function') {
			evFunc(evObj);
		}
		else {
			console.log('evFunc not a function');
		}
	}
};
var PrintUtil={
		printPdf: function (_containerId,_name,_format,_orient,_cbFunc) {
			var opt = {
					  margin:       0,
					  filename:     _name+'.pdf',
					  image:        { type: 'svg', quality: 1 },
					  html2canvas:  { scale: 1  },
					  jsPDF:        { unit: 'pt', format: _format, orientation: _orient }
					};
			var element = document.getElementById(_containerId);
			var _html=element.innerHTML;
			console.log('_html='+_html);
			html2pdf().set(opt).from(element).save().then(_cbFunc);
		}
};
//--------- DlgUtil --------------------------------------------------------------------------------------
var DlgUtil={
		dlg:[],
		buildPopupGrid: function (dlgId,gridId,_title,_width,_height) {
			//popup 1 grid
			$('#'+dlgId).html('<table id="'+gridId+'"></table><div id="pager_'+gridId+'"></div>');
		    dlgPopup = new jBox('Modal', {
		        title: _title,
		        closeOnClick:false,
		        closeButton:'title',
		        overlay: true,
		        content: $('#'+dlgId),
		        draggable: 'title',
		        width: _width,
		        height: _height,
		        onClose: function() {
		            EventUtil.raiseEvent(dlgId+'_onClose',dlgId);
		        }
		    });
		    return dlgPopup;
		},
showMsg: function (msgInfo,_func,_delay,_css) {
	
	//DlgUtil.showMsg("Nội dung thông báo","Thông báo",0);
	//alert(msgInfo);
	alertify.set({
		labels : {
			ok     : "Đồng ý",
			cancel : "Hủy bỏ"
		},
		delay : 5000,
		buttonReverse : false,
		buttonFocus   : "ok"
	});
	console.log('showMsg _delay='+_delay);
	alertify.alert(msgInfo,_func,_css,_delay);
	/*
	$.waitUntil(function(){
		console.log('waitUntil.waitFlag='+waitFlag);
		return !waitFlag;
    }, function(){}, function(){},10,1000);
    */
    
},

showConfirm: function (msgInfo,_func,_delay,_titleOkButton,_titleCancelButton) {
	//DlgUtil.showMsg("Nội dung thông báo","Thông báo",0);
	//alert(msgInfo);
	alertify.set({
		labels : {
			ok     : _titleOkButton ? _titleOkButton : "Đồng ý",
			cancel : _titleCancelButton ? _titleCancelButton : "Thoát"
		},
		delay : 5000,
		buttonReverse : false,
		buttonFocus   : "ok"
	});
	alertify.confirm(msgInfo,_func,"",_delay);
},
buildPopupUrl: function (dlgName,dlgId,_url,_var,_title,_width,_height,_opt) {
//dlgName: Tên dialog, sử dụng để điều khiển đóng mở dialog
//dlgId: Id thẻ div chứa nội dung dialog
//_url: url nội dung dialog
//_var: biến truyền vào dialog
//_title,_width,_height: Tiêu đề, độ rộng, chiều cao của dialog	
	dlgId=dlgName;
			if ($('body').find("#"+dlgId).length > 0 ) {
//		        console.log('divHidden.html='+$('#divHidden').html());
				//$('#dlgCommentifmView').attr("style",'width: '+_width+'px; height: '+_height+'px;')
		    }
			else {
				var _html='';
				_html+='<div id="'+dlgId+'" style="width: 100%; display: none">';
				_html+='<iframe src="" id="'+dlgId+'ifmView" width="'+_width+'" height="'+_height+'" frameborder="1"></iframe>';
				_html+='</div>';
				$('body').append(_html);
			}
			console.log('iframe--------------------------_width='+_width);
			//$('#'+dlgId+'ifmView').css("width",_width-30);
			//$('#'+dlgId+'ifmView').css("height",_height-30);
			
			$('#'+dlgId+'ifmView').css("width",_width);
			//$('#'+dlgId+'ifmView').css("height",_height+11);
//			console.log('#'+dlgId+'ifmView.height'+_height);
			$('#'+dlgId+'ifmView').height(_height);
			
			EventUtil.setVar("dlgVar",_var);
			$('#'+dlgId+'ifmView').attr("src",_url+'&showMode=dlg');
			var __opts={
			        title: _title,
			        theme:'ModalBorder',
			        closeOnEsc: false,
			        closeOnClick:false,
			        closeButton:'title',
			        overlay: true,
			        zIndex: 10000,
			        content: $('#'+dlgId),
			        draggable: 'title',
			        width: _width,
			        height: _height,
			        onClose: function() {
			        	console.log('raiseEvent onClose ='+dlgName);
			            EventUtil.raiseEvent(dlgName+'_onClose',dlgName);
			        }
			    };
			if(_opt) {
				__opts=$.extend(__opts,_opt);
			}
		    dlgPopup = new jBox('Modal',__opts);
		    this.dlg[dlgName]=dlgPopup;
		    return dlgPopup;
		},
    buildPopupUrlNoTitle: function (dlgName, dlgId, _url, _var, _title, _width, _height, _opt) {
//dlgName: Tên dialog, sử dụng để điều khiển đóng mở dialog
//dlgId: Id thẻ div chứa nội dung dialog
//_url: url nội dung dialog
//_var: biến truyền vào dialog
//_title,_width,_height: Tiêu đề, độ rộng, chiều cao của dialog
        dlgId = dlgName;
        if ($('body').find("#" + dlgId).length > 0) {
//		        console.log('divHidden.html='+$('#divHidden').html());
        } else {
            var _html = '';
            _html += '<div id="' + dlgId + '" style="width: 100%; display: none">';
            _html += '<iframe src="" id="' + dlgId + 'ifmView"	frameborder="0"></iframe>';
            _html += '</div>';
            $('body').append(_html);
        }

        $('#' + dlgId + 'ifmView').width(_width).height(_height);

        EventUtil.setVar("dlgVar", _var);
        $('#' + dlgId + 'ifmView').attr("src", _url + '&showMode=dlg');
        var __opts = {
            // title: _title,
            theme: 'ModalBorder',
            closeOnEsc: false,
            closeOnClick: false,
            // closeButton:'title',
            overlay: true,
            zIndex: 10000,
            content: $('#' + dlgId),
            // draggable: 'title',
            width: _width,
            height: _height + 5,
            onClose: function () {
                console.log('raiseEvent onClose =' + dlgName);
                EventUtil.raiseEvent(dlgName + '_onClose', dlgName);
            }
        };
        if (_opt) {
            __opts = $.extend(__opts, _opt);
        }
        dlgPopup = new jBox('Modal', __opts);
        this.dlg[dlgName] = dlgPopup;
        return dlgPopup;
    },
    buildPopupDiv: function (dlgName,dlgId,_title,_content,_width,_height,_opt) {
		//popup 1 grid
        if ($('body').find("#" + dlgId).length > 0) {
		    console.log('found='+$('#'+dlgId).html());
        } else {
        	console.log('NOT found='+$('#'+dlgId).html());
            var _html = '';
            _html += '<div id="' + dlgId + '" class="container" style="width: 100%; display: none">';
            _html += '</div>';
            $('body').append(_html);
            //$('#'+dlgId).append(_content);
            _content.appendTo('#'+dlgId);
        }
		var __opts={
		        title: _title,
		        closeOnEsc: false,
		        closeOnClick:false,
		        closeButton:'title',
		        overlay: true,
		        content: $('#'+dlgId),
		        draggable: 'title',
		        width: _width,
		        height: _height,
		        onClose: function() {
		        	EventUtil.raiseEvent(dlgName+'_onClose',dlgName);
		        }
		    };
		if(_opt) {
			__opts=$.extend(__opts,_opt);
		}
	    dlgPopup = new jBox('Modal',__opts );
	    this.dlg[dlgName]=dlgPopup;
	    return dlgPopup;
	},
buildPopup: function (dlgName,dlgId,_title,_width,_height,_opt) {
			//popup 1 grid
			//var _dlgName = Object.create(dlgName);
			var __opts={
			        title: _title,
			        closeOnEsc: false,
			        closeOnClick:false,
			        closeButton:'title',
			        overlay: true,
			        content: $('#'+dlgId),
			        draggable: 'title',
			        width: _width,
			        height: _height,
			        onClose: function() {
			        	EventUtil.raiseEvent(dlgName+'_onClose',dlgName);
			        }
			    };
			if(_opt) {
				__opts=$.extend(__opts,_opt);
			}
		    dlgPopup = new jBox('Modal',__opts );
		    this.dlg[dlgName]=dlgPopup;
		    return dlgPopup;
		},
    buildPopupNoTitle: function (dlgName,dlgId,_title,_width,_height,_opt) {
        //popup 1 grid
        //var _dlgName = Object.create(dlgName);
        var __opts={
            // title: _title,
            closeOnEsc: false,
            closeOnClick:false,
            // closeButton:'title',
            overlay: true,
            content: $('#'+dlgId),
            // draggable: 'title',
            width: _width,
            height: _height,
            onClose: function() {
                EventUtil.raiseEvent(dlgName+'_onClose',dlgName);
            }
        };
        if(_opt) {
            __opts=$.extend(__opts,_opt);
        }
        dlgPopup = new jBox('Modal',__opts );
        this.dlg[dlgName]=dlgPopup;
        return dlgPopup;
    },
open: function (dlgName){
	if(this.dlg[dlgName]) {
		this.dlg[dlgName].open();
	}
},
close: function (dlgName){
	if(this.dlg[dlgName]) {
		this.dlg[dlgName].close();
	}
},
/**
 * Load URL form vào div container
 * @param {string} divId - ID của thẻ div target
 * @param {string} url - URL của form cần load
 * @param {string} urlParams - Tham số truyền vào URL (optional)
 * @param {number} width - Chiều rộng iframe (optional, default: 100%)
 * @param {number} height - Chiều cao iframe (optional, default: 400px)
 * @param {object} options - Các tùy chọn khác (optional)
 */
loadFormToDiv: function(divId, url, urlParams, width, height, options) {
    // Thiết lập giá trị mặc định
    width = width || '100%';
    height = height || 400;
    urlParams = urlParams || '';
    options = options || {};
    
    // Kiểm tra xem div đã tồn tại chưa
    if ($('#' + divId).length === 0) {
        // Tạo div nếu chưa có
        var divHtml = '<div id="' + divId + '" style="width: 100%; height: auto;"></div>';
        $('body').append(divHtml);
        console.log('Created new div: ' + divId);
    }
    
    // Xây dựng URL đầy đủ
    var fullUrl = url;
    // if (urlParams) {
    //     var separator = url.indexOf('?') !== -1 ? '&' : '?';
    //     fullUrl = url + separator + urlParams;
    // }
    
    // Thêm showMode=embed để phân biệt với popup
    var embedSeparator = fullUrl.indexOf('?') !== -1 ? '&' : '?';
    fullUrl = fullUrl + embedSeparator + 'showMode=embed';
    
    // Tạo iframe content
    var iframeId = divId + '_iframe';
    var iframeHtml = '<iframe id="' + iframeId + '" src="' + fullUrl + '" ' +
                     'width="' + width + '" height="' + height + '" ' +
                     'frameborder="0" scrolling="auto" style="border: none;"></iframe>';
    
    // Inject iframe vào div
    $('#' + divId).html(iframeHtml);
    
    // Xử lý callback khi iframe load xong
    $('#' + iframeId).on('load', function() {
        console.log('Form loaded successfully into div: ' + divId);
        
        // Gọi callback nếu có
        if (options.onLoad && typeof options.onLoad === 'function') {
            options.onLoad(divId, iframeId);
        }
        
        // Raise event
        EventUtil.raiseEvent(divId + '_onFormLoaded', {
            divId: divId,
            iframeId: iframeId,
            url: fullUrl
        });
    });
    
    // Xử lý lỗi
    $('#' + iframeId).on('error', function() {
        console.error('Failed to load form into div: ' + divId);
        $('#' + divId).html('<div style="padding: 20px; color: red; text-align: center;">Lỗi: Không thể tải form từ URL: ' + url + '</div>');
        
        if (options.onError && typeof options.onError === 'function') {
            options.onError(divId, url);
        }
    });
    
    // Trả về object để có thể điều khiển
    return {
        divId: divId,
        iframeId: iframeId,
        url: fullUrl,
        reload: function() {
            $('#' + iframeId).attr('src', fullUrl);
        },
        hide: function() {
            $('#' + divId).hide();
        },
        show: function() {
            $('#' + divId).show();
        },
        remove: function() {
            $('#' + divId).remove();
        }
    };
},
tunnel: function (fn) {
	/*
	var fnc=function(e){
		alert('e.msg='+e.msg);
		//DlgUtil.close("dlgCDDV");
	};
	*/
    fn(EventUtil.eventPool,EventUtil.varPool);
},
moveEvent: function (_evt,_var) {
	EventUtil.eventPool=$.extend(EventUtil.eventPool,_evt);
	EventUtil.varPool=$.extend(EventUtil.varPool,_var);
},
openForm: function (url,width,height,func) {	
	form=window.open(url, '_blank', 'toolbar=no,location=no,scrollbars=yes,directories=0,status=yes,menubar=no,resizable=yes, copyhistory=no, width='+width+', height='+height+',left=50,top=50');
	form.callbackHandler=func;
	return form;
}
}
//--------- ToolbarUtil ------------------------------------------------------------------------------------
var ToolbarUtil={
		__toolbar:[],
		__iconPrefix:'glyphicon glyphicon-',
		build:function(tbrId,ctl_ar,icoPrefix) {
			var _self=this;
			if(icoPrefix) this.__iconPrefix=icoPrefix;
			this.__toolbar[tbrId]=new _self.JsToolbar(tbrId,this.__iconPrefix);
			if(ctl_ar) {
				//console.log('1ctl_ar='+JSON.stringify(ctl_ar));
				this.__toolbar[tbrId].buildToolbar(ctl_ar);
			}
			return this.__toolbar[tbrId];
		},
		getToolbar:function(tbrId) {
			return this.__toolbar[tbrId];
		},
		JsToolbar: function (toolbarId,iconPrefix){
			var __toolbarId=toolbarId;
			var __iconPrefix=iconPrefix;
			var __items=[];
			var __htmls=[];
			var _self=this;
			this.buildToolbar=function(ctl_ar){
				//console.log('2ctl_ar='+JSON.stringify(ctl_ar));
				for(var i1=0;i1<ctl_ar.length;i1++) {
					var ctl=ctl_ar[i1];
					//console.log('ctl['+i1+']='+JSON.stringify(ctl));
					_self.addToolbarCtl(ctl,true);
				}
				$('#'+__toolbarId).html(__htmls.join(""));
				//bindEvent();
				
			}
			this.addEvent=function(ctlId,evtName, evtFunc) {
				$('#'+__toolbarId+ctlId).on(evtName,evtFunc);
			}
			this.setValue=function(ctlId,_val) {
				return $('#'+__toolbarId+ctlId).val(_val);
			}
			this.getValue=function(ctlId) {
				return $('#'+__toolbarId+ctlId).val();
			}
			this.setCSS=function(ctlId,_attr,_val) {
				$('#'+__toolbarId+ctl.id).css(_attr,_val);
			}
			this.setAttr=function(ctlId,_attr,_val) {
				$('#'+__toolbarId+ctl.id).attr(_attr,_val);
			}
			this.removeAttr=function(ctlId,_attr,_val) {
				$('#'+__toolbarId+ctl.id).removeAttr(_attr);
			}
			
			this.addToolbarCtl=function(_ctl,_flag) {
				//ctlType,ctlId,ctlIcon,ctlText,ctlChild
				//ctlChild=[{id:'',text:'',icon:'',hlink:''}]
				var toolbar=$('#'+__toolbarId);
				//alert(toolbar);
				var _html='';
				var _btnClass="wd100";
				if(_ctl.cssClass) {
					_btnClass=_ctl.cssClass;
				}
				if(_ctl.type=='button') {
					_html+='<button type="button" id="'+__toolbarId+_ctl.id+'" class="btn btn-lg btn-default '+_btnClass+'"><span class="'+__iconPrefix+_ctl.icon+'" ></span>&nbsp;'+_ctl.text+'&nbsp;</button>';
				}
				else if(_ctl.type=='buttongroup') {
					_html+='<div class="btn-group '+_btnClass+'" role="group" >';
					_html+='  <button type="button" id="'+__toolbarId+_ctl.id+'" class="btn btn-default dropdown-toggle" data-toggle="dropdown" aria-haspopup="true" aria-expanded="false"  style="width:100%;">';
					_html+='    <span class="'+__iconPrefix+_ctl.icon+'"></span>&nbsp;'+_ctl.text+'&nbsp;<span class="caret"></span>';
					_html+='  </button>';
					_html+='  <ul class="dropdown-menu">';
					var _cls='';
					for(var i1=0;i1<_ctl.children.length;i1++) {
						var item=_ctl.children[i1];
						if(item.group) {
							_cls='&nbsp;&nbsp;&nbsp;&nbsp;';
							_html+='<li style="background-color:#004f9e!important" id="'+__toolbarId+item.id+'"><a href="#"><i class="'+__iconPrefix+'folder-open"></i>&nbsp;&nbsp;'+item.text+'</a></li>';
						}
						else {
							_html+='<li id="'+__toolbarId+item.id+'"><a href="'+item.hlink+'">'+_cls+'<i class="'+__iconPrefix+item.icon+'"></i>&nbsp;&nbsp;'+item.text+'</a></li>';
						}
						
					}
					_html+='    </ul>';
				  	_html+='</div>';
				}
				else if(_ctl.type=='textbox') {
					_html+='<input type="text" id="'+__toolbarId+_ctl.id+'" class="input-sm" placeholder="'+_ctl.text+'">';
				}
				else if(_ctl.type=='datetime') {
					_html+='<div class="input-group inline" >';	
					_html+='<input type="text" id="'+__toolbarId+_ctl.id+'" class="input-sm" data-mask="00/00/0000" placeholder="dd/MM/yyyy">';
					_html+='<span class="btn input-group-addon glyphicon glyphicon-calendar" style="display:inline-block;height:28px; width: 32px; padding: 6px 4px; top:0;" type="sCal"  onclick="NewCssCal(\''+__toolbarId+_ctl.id+'\',\'ddMMyyyy\',\'dropdown\',false,\'24\',true)"></span>';
					_html+='</div>';
				}
				else if(_ctl.type=='label') {
					_html+='<span id="'+__toolbarId+_ctl.id+'" class="inline navbar-right panel-title" style="padding: 4px 4px; top:0;">'+_ctl.text+'&nbsp;&nbsp;</span>';
				}
				__items.push(_ctl);
				__htmls.push(_html);
				if(!_flag) toolbar.html(__htmls.join(""));
			}
			this.clearAll=function() {
				$('#'+__toolbarId).html("");
				__currentButton=null;
				//__handler=[];
				__items=[];
				__htmls=[];
			}
			
		}
	};


//--------- ComboUtil --------------------------------------------------------------------------------------
$.fn.filterLike = function(textbox, selectSingleMatch) {
	  return this.each(function() {
	    var select = this;
	    var options = [];
	    $(select).find('option').each(function() {
	      options.push({value: $(this).val(), text: $(this).text()});
	    });
	    //console.log('filterLike'+JSON.stringify(options));
	    $(select).data('options', options);
	    $('#'+textbox).bind('change keyup', function() {
	      var options = $(select).empty().scrollTop(0).data('options');
	      var search = $.trim($(this).val());
	      var searchReg = '';
	      for(i=0;i<search.length;i++){
	    	  searchReg+='.*'+search[i];
	      }
	      searchReg+='.*';
	      var regex = new RegExp(searchReg,'gi');
	 
	      $.each(options, function(i) {
	        var option = options[i];
	        if(option.text.match(regex) !== null) {
	          $(select).append(
	             $('<option>').text(option.text).val(option.value)
	          );
	        }
	      });
	      if (selectSingleMatch === true && 
	          $(select).children().length === 1) {
	        $(select).children().get(0).selected = true;
	        $(select).change();
	      }
	    });
	  });
	};
var ComboUtil={
showListCtl:function (_lstCtl,_data){
	//"cboFIELD=ICD10CODE:ICD10NAME,txtField1=IDC10CODE,txtField2=ICD10NAME"
	var map_ar=_lstCtl.split(",");
	for(var i1=0;i1<map_ar.length;i1++) {
		var fld_ar=map_ar[i1].split('=');
		if( $("#"+fld_ar[0]).is("select") ) {
			var _flds=fld_ar[1].split(":");
			if(_flds.length==2) {
				this.showValueText(fld_ar[0], _data[_flds[0]], _data[_flds[1]]);
			}
			else {
				$("#"+fld_ar[0]).val(_data[fld_ar[1]]);
			}
		}
		else {
			$("#"+fld_ar[0]).val(_data[fld_ar[1]]);
		}
	}
},		
showValueText: function() {
	var par_len=arguments.length;
	var _startIdx=0;
	var _container='';
	if(par_len==4) {
		_container='#'+arguments[0]+' ';
		_startIdx=1;
	}
	cboId=arguments[_startIdx];
	_val=arguments[_startIdx+1];
	_text=arguments[_startIdx+2];
	
	if( $(_container+"#"+cboId).is("select") ) {
		if ( $(_container+"#"+cboId+" option[value='"+_val+"']").length == 0 ){
			$(_container+"#"+cboId).append("<option value='"+_val+"' selected >"+_text+"</option>");
		}
		else {
			$(_container+"#"+cboId+" option[value='"+_val+"']").attr("selected","selected");
		}
	}
	else if($(_container+"#"+cboId).is("input:text")) {
		$(_container+"#"+cboId).val(_text);
		$(_container+"#"+cboId).attr("val",_val);
	}
},

getComboText: function(cboId) {
	var _val=$("#"+cboId).val();
	return $("#"+cboId).find("option[value='"+_val+"']").text();
},
findByExtra: function(cboId,_extval,_idx) {
	if(!_idx) _idx=0;
	console.log('ComboUtil.findByExtra '+cboId+'='+_extval);
	$("#"+cboId).find("option[extval"+_idx+"='"+_extval+"']").attr("selected","selected");
	$("#"+cboId).change();
	$("#"+cboId).focus();
	//var val=$("#"+cboId).find("option[extval='"+_extval+"']").val();
	//$("#"+cboId).val(val).change();
	//$("#"+cboId).trigger("change");
},
selectFirstOption: function(comboid) {
	if($('#'+comboid+' option').length>0) {
		$('#'+comboid+' :nth-child(1)').prop('selected', true);
		//console.log('trigger change');
		$('#'+comboid).trigger("change");
	}
},
_loadOptions: function (combo_id, value, rowSel, _defOpt)
{
		//console.log('ComboUtil.getComboTag_loadOptions '+combo_id+'.value.length='+value.length);
		var cboList=combo_id.split(",");
		var _html='';
		if(_defOpt.value || _defOpt.value==''){
			_html+='<option value="'+htmlEncode(_defOpt.value)+'">'+FormUtil.unescape(_defOpt.text)+'</option>';
		}
		var optGroupLabel = '';
		var optGroup;
		var openGroup=false;		
		for (var i = 0; i < value.length; i++)
		{
			if(_defOpt.group) {
				if (optGroupLabel != value[i][2]) {
					if(openGroup) {
						_html+='</optgroup>';
					}
					openGroup=true;
					optGroupLabel = value[i][2];
					_html+='<optgroup label="'+optionLabel+'">';
				}
			}
			
			if(value[i].length >=2){
				var extval='';
				if(_defOpt.extval) {
					//console.log('value[i].length='+value[i].length+' value[i]='+JSON.stringify(value[i]));
					var cnt=value[i].length-2;
					//extval=' extval="'+value[i][2]+'"';
					extval='';
					if(cnt>0) {
						for(var i1=0;i1<cnt;i1++) {
							extval+=' extval'+i1+'="'+value[i][2+i1]+'"';
						}
					}
					
				}
				var _selected='';
				if(value[i][0] == rowSel) {
					_selected=' selected="selected" ';
				}
				_html+='<option value="'+value[i][0]+'" '+extval+' '+_selected+'>'+FormUtil.unescape(value[i][1] ? value[i][1] : '')+'</option>';
			}

		}
		if(_defOpt.group && openGroup) {
			_html+='</optgroup>';
		}
		for(var i1=0;i1<cboList.length;i1++) {
			console.log('_loadOptions.'+cboList[i1]);
			var elem = $('#'+cboList[i1]);
			if(!elem) continue;
			elem.empty();
			elem.append(_html);
			if(elem.attr("filterLike")) {
    			var filterBy=elem.attr("filterLike");
    			//console.log('filterLike='+elem.attr("id")+' sql='+filterBy);
    			$('#'+cboList[i1]).filterLike(filterBy, true);
    		}
		}
},
getComboMultiSelect: function (comboid,sql,sqlPar){
	jsonrpc.AjaxJson.dbExecuteQuery("",sql,sqlPar,function(data) {
		var data_ar = $.parseJSON(data);
		//console.log("--------------------filter_ar: "+ JSON.stringify(data_ar));
		var options = [];
		for (var i=0;i<data_ar.length;i++){
			var _row = data_ar[i];
			if(_row[2])
				options.push({"label": _row[1], "title": _row[1], "value": _row[0], "selected": true});
			else
				options.push({"label": _row[1], "title": _row[1], "value": _row[0]});
		}
		//console.log("--------------------filter_ar1: "+ JSON.stringify(options));
		$('#'+comboid).multiselect('dataprovider', options);
		$('#'+comboid).multiselect('refresh');
	});
},
setDataComboMultiSelect: function (comboid,options){
	$('#'+comboid).multiselect('dataprovider', options);
	$('#'+comboid).multiselect('refresh');
},
getMultiCheckedItems: function (comboid){
	 var brands = $('#'+comboid+' option:selected');
     var selected = [];
     $(brands).each(function(index, brand){
         selected.push([$(this).val()]);
     });
     return selected;
},
getMultiCheckedTexts: function (comboid){
	var brands = $('#'+comboid+' option:selected');
    var selected = [];
    $(brands).each(function(index, brand){
        selected.push([$(this).text()]);
    });
    return selected;
},
getComboTag: function (comboid,sql,sqlPar,rowSel,defOpt,sqlType,cache,callback,extOpt) {
	//extOpt={search: true, searchText: 'Tìm kiếm'};
	return this.getComboTagEx(comboid,"",sql,sqlPar,rowSel,defOpt,sqlType,cache,callback,extOpt);
},
setComboData: function(comboid,defOpt,textProp,valProp,data) {
	$('#'+comboid).empty();
	if(defOpt) {
		$('#'+comboid).append(new Option(defOpt['text'],defOpt['value']));
	}
	if(data.length>0) {
		data.map((item) => {
			$('#'+comboid).append(new Option(item[textProp],item[valProp]));
		})
	}
	$('#'+comboid).select2();
},
getComboTagEx: function (comboid,db_name,sql,sqlPar,rowSel,defOpt,sqlType,cache,callback,extOpt)
{	//getComboTag("cboId","select * from t",[],"1",{value:'',text:''},'sql','',cbFunc);
	console.log('getComboTag='+comboid+' sql='+sql+" sqlPar="+JSON.stringify(sqlPar));
	//console.log('1sql='+sql+' sqlPar='+sqlPar);
	var vlist;			
	//defer = $.Deferred();
	var _that=this;
	if(cache && cache!='') {
		//console.log('cache='+cache);
		cacheData=$.localStorage.get(cache);
	}
	else {
		cacheData=null;
	}
	
	if(!sql) {
		vlist=[];
		_that._loadOptions(comboid,vlist, rowSel, defOpt);
		if (callback && typeof callback=='function') {
			callback();
		}
	}
	else if(cacheData) {
		//console.log('cacheData');
		vlist=cacheData;
		//defer.resolve(vlist);
		if(cache && cache!='') {
			$.localStorage.set(cache,vlist);
		}
		_that._loadOptions(comboid,vlist, rowSel, defOpt);
		if (callback && typeof callback=='function') {
			callback();
		}
	}
	else {
		//console.log('NOT cacheData');
		if(callback==false) {
			var data;
			if(sqlType=='sp') {
				data=jsonrpc.AjaxJson.dbCALL_SP_R(db_name,sql,sqlPar,[]);
				//data=jsonrpc.AjaxJson.ajaxCALL_SP_O(sql,sql_par);
			}
			else {
				data=jsonrpc.AjaxJson.dbExecuteQuery(db_name,sql,sqlPar);
			}
			//console.log('sql='+sql+' sqlPar='+sqlPar+' DATA='+data);
			//vlist = $.parseJSON(data);
			if (data) {
				vlist = { result: data };
				//defer.resolve(vlist);
				if(cache && cache!='') {
					$.localStorage.set(cache,vlist.result);
				}
				_that._loadOptions(comboid,vlist.result, rowSel, defOpt);
			}					
		}
		else {
			if(sqlType=='sp') {
				jsonrpc.AjaxJson.dbCALL_SP_R(db_name,sql,sqlPar,[],function(data) {
					//console.log('sql='+sql+' sqlPar='+sqlPar+' DATA='+data);
					vlist = $.parseJSON(data);
					var _result=$.parseJSON(vlist.result);
					//defer.resolve(vlist);
					if(cache && cache!='') {
						$.localStorage.set(cache,_result);
					}
					
					_that._loadOptions(comboid,_result, rowSel, defOpt);
					if (callback && typeof callback=='function') {
						callback();
					}
				});
			}
			else {
				jsonrpc.AjaxJson.dbExecuteQuery(db_name,sql,sqlPar,function(data) {
					console.log('-----@@@@@@@sql='+sql+'\n sqlPar='+JSON.stringify(sqlPar));
					console.log('data='+data);
					if(data) {
						if(typeof data =="string") {
							vlist = $.parseJSON(data);
						}
						else {
							vlist = data;
						}
						
						//vlist = data;
						console.log('vlist.length='+vlist.length);
						//defer.resolve(vlist);
						if(cache && cache!='') {
							$.localStorage.set(cache,vlist);
						}
						_that._loadOptions(comboid,vlist, rowSel, defOpt);
						if (callback && typeof callback=='function') {
							callback();
						}
					}
				});
			}
		}
		if(extOpt) {
			//extOpt={search: true, searchText: 'Tìm kiếm', okCancelInMulti: true, selectAll: true };
			$('#' + comboid).SumoSelect(extOpt);
		}
		//
	}
	//defer.done(function(vlist) {
		
	//});
},

select2Load: function (comboid,db_name,sql,sqlPar,sqlType,_flds,template)
{	
	var _template = template || '<span class="fa {icon}"></span> {text}';	
	if(!_flds) _flds='ID,ICON,NAME';
	var fld_ar=_flds.split(',');
	var _fncMapItem=function(item,index) {
		var newItem=new Object();
		newItem.id=item[fld_ar[0]];
		newItem.icon=item[fld_ar[1]];
		newItem.text=item[fld_ar[2]];
		return newItem;
	};
	
	var data;
	if(sqlType=='sp') {
		data=jsonrpc.AjaxJson.dbCALL_SP_O(db_name,sql,sqlPar,[]);
	}
	else {
		data=jsonrpc.AjaxJson.dbExecuteQueryO(db_name,sql,sqlPar);
	}
//			console.log(data);
	var rtData=JSON.parse(data);
	rtData = rtData.map(_fncMapItem);	
	var opt = { width: '100%',
			language: "vi",
			allowClear: true,
			placeholder: "",
		    minimumInputLength: 0,
		    data: rtData,
		    
		    templateResult: function(option,elm) {    
		    	var rt='';
//				    	console.log(option);
		    	if (option)
		    	{				    		 
		    		if(!option.children) {
		    			rt = _template;				    		
			    		for(key in option) {
			    			rt=rt.replaceAll("{"+key+"}",option[key] || '');
			    		}
		    		}
		    		else {
		    			rt = _templateGroup;				    		
			    		for(key in option) {
			    			rt=rt.replaceAll("{"+key+"}",option[key] || '');
			    		}
		    		}
		    		
		    		return rt;
		    	}	    		    	
		    },		    
		    templateSelection: function (option,elm,x) {				    	
		    	if (elm) {		    		
		    		var rt = _template;				    	
		    		for(key in option) {
		    			rt=rt.replaceAll("{"+key+"}",option[key] || '');
		    		}
		    		return rt;
		    	}				    	
	        },
		    dropdownCssClass: "bigdrop", // apply css that makes the dropdown taller
		    escapeMarkup: function (m) { return m; }		    
		};
	$elm = $('#'+comboid);  
	$elm.empty().trigger("change");
	$elm.select2(opt);
},
select2LazyLoad: function(comboid,_strSQL, sql_par, _flds, template,_opt,_isGroup,_srcParIdx) {
	//var _template = template || "<b style='margin-right:8px;'>{id}</b> {text}";
	var _template = template || '<span class="fa {icon}"></span> {text}';
	var _templateGroup = "<b style='margin-right:8px;color:#3c8dbc'><i class='fa fa-folder'></i> {text}</b> ";	
	var MAX_ROW=30;			 
	if(!_flds) _flds='ID,NAME';
	var fld_ar=_flds.split(',');
	var _fncMapItem=function(item,index) {
		var newItem=new Object();
		//chinhnd
		newItem.id=item[fld_ar[0]];
		newItem.text=htmlEncode(item[fld_ar[1]]);
		for(var i1=2;i1<fld_ar.length;i1++) {
			newItem[fld_ar[i1]]=item[fld_ar[i1]];
		}
		return newItem;
	};
	var _fncSetAttr=function(item,elem) {
		for(var i1=2;i1<fld_ar.length;i1++) {
			elem.attr(fld_ar[i1],item[fld_ar[i1]]);
		}
	};
	var opt = { width: '100%',
			language: "vi",
			allowClear: true,
			placeholder: "",
		    minimumInputLength: 0,
		    ajax: {
		    	delay: 250,
		    	url: jsonrpc.AjaxJson.serviceURL,
		    	dataType: 'json',	       
		        data: function (params) {		        	
		        	var search_key = params.term || '';    		        	
		        	var _par = sql_par.slice(0);
		        	search_key = replaceAll(search_key.trim().toUpperCase(),' ','%');
		        	if(_srcParIdx){
		        		for(var i=0;i<_srcParIdx.length;i++)
		        			//_par.push({"name":_srcParIdx[i],"value":search_key});
		        			_par.splice(_srcParIdx, 0, {"name":_srcParIdx[i],"value":search_key})
		        	}
		        	else
		        		//_par.push({"name":"[0]","value":search_key});
		        		_par.splice(_srcParIdx, 0, {"name":"[0]","value":search_key})
		        	//console.log("_par="+JSON.stringify(_par));
		        		_postdata= {
		    			 	"func":"ajaxExecuteQueryPaging","fcode":jsonrpc.AjaxJson.fcode,
		    			 	"uuid":jsonrpc.AjaxJson.uuid,
		    			 	"fcode":jsonrpc.AjaxJson.fcode,
		    			 	"params":[RSUtil.encode(_strSQL)],
		    			 	"options":_par
		    			 };	
		    		
		    		return {postData:JSON.stringify(_postdata), page:params.page || 1, rows:MAX_ROW};
		          },
		          processResults: function (data, params) {	
		        	  console.log(JSON.stringify(data))
		        	  params.page = params.page || 1;
		        	  var rt = data.rows;
		        	  //console.log('1.rt='+JSON.stringify(rt));
		        	       
		        	  var group_list={};
		        	  if(!_isGroup) {
		        		  if(_fncMapItem && typeof _fncMapItem == 'function') {
			        		  rt = rt.map(_fncMapItem);
	        			  }
		        	  }
		        	  else  {
		        		  for(var i1=0;i1<rt.length;i1++) {
		        			  var _row=rt[i1];
		        			  var parent_id=_row['PARENT_ID'];
		        			  var parent_name=_row['PARENT_NAME'];
		        			  if(!group_list[parent_id]) {
		        				  group_list[parent_id]={text:parent_name,children:[]};
		        			  }
//				        			  console.log('1._row[fld_ar[0]]='+_row[fld_ar[0]]);
		        			  if(_row[fld_ar[0]]) {
		        				  var newItem={};
		        				  newItem.id=_row[fld_ar[0]];
		        				  newItem.text=_row[fld_ar[1]];
		        				  group_list[parent_id].children.push(newItem);
		        			  }
		        		  }
		        		  rt=[];
		        		  for(_key in group_list) {
				    			rt.push(group_list[_key]);
				    	  }
					  }
		        	  
		        	  //console.log('2.rt='+JSON.stringify(rt));
		        	  /*
		        	  rt= [{
			        		  text: 'Cha 1', children: [
        	                        {id: '1.1', text: 'Con 1.1'},
        	                        {id: '1.2', text: 'Con 1.2'}
        	                    ]
		        	  		},
		        		  	{
		        	            text: 'Cha 2', children: [
		        	            	{id: '2.1', text: 'Con 2.1'},
        	                        {id: '2.2', text: 'Con 2.2'}
		        	             ]
		        	         }];
		        	  */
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
		    	var rt='';
		    	//console.log(option);
		    	if (option)
		    	{
					//hiếu fix bug
					if(option.hasOwnProperty('text') && option['text'] === 'Đang tìm…') {
						option['id'] = '';
					}
		    		if(!option.children) {
		    			rt = _template;				    		
			    		for(key in option) {
			    			rt=rt.replaceAll("{"+key+"}",option[key] || '');
			    		}
		    		}
		    		else {
		    			rt = _templateGroup;				    		
			    		for(key in option) {
			    			rt=rt.replaceAll("{"+key+"}",option[key] || '');
			    		}
		    		}
		    		return rt;
		    	}	    		    	
		    },		    
		    templateSelection: function (option,elm,x) {				    	
		    	if (elm) {		    		
		    		var rt = _template;				    	
		    		for(key in option) {
		    			rt=rt.replaceAll("{"+key+"}",option[key] || '');
		    		}
		    		return rt;
		    	}				    	
	        },
		    dropdownCssClass: "bigdrop", // apply css that makes the dropdown taller
		    escapeMarkup: function (m) { return m; }		    
		};
	if (_opt) {
		opt = $.extend(true,{}, opt, _opt);
	}    	
	$elm = $('#'+comboid);    	
	$elm.select2(opt);    
	if (opt.customClass && $elm.hasClass(opt.customClass)) {    		
		$elm.next().addClass(opt.customClass);
	}
},
initComboGrid: function (cboId,_sql,_sql_par,_wd,_col,_selfnc) {
	//comboGrid_init	
var _self=this;
			var ATTRIB_LABEL=0;
			var ATTRIB_NAME=1;
			var ATTRIB_WIDTH=2;
			var ATTRIB_FORMAT=3;
			var ATTRIB_HIDDEN=4;
			var ATTRIB_ALIGN=5;	
			
			var cbo_url=this.loadGridBySql(_sql,_sql_par);
			var arHdr = _col.split(";");
			var _model=[];
			
			for(var j = 0;j<arHdr.length;j++) {
				var colAttr=arHdr[j].split(",");
				var colInfo=new Object();
				colInfo.label=colAttr[ATTRIB_LABEL];
				colInfo.columnName=colAttr[ATTRIB_NAME];
				colInfo.width=colAttr[ATTRIB_WIDTH];
				if(colAttr[ATTRIB_HIDDEN]=="t") {
					colInfo.hidden=true;
				}
				
				if(colAttr[ATTRIB_ALIGN]=="l") {
					colInfo.align="left";
				}
				else if(colAttr[ATTRIB_ALIGN]=="r") {
					colInfo.align="right";
				}
				else if(colAttr[ATTRIB_ALIGN]=="c") {
					colInfo.align="center";
				}
				/*
				if (colAttr[ATTRIB_FORMAT] && colAttr[ATTRIB_FORMAT] != "0") {			
					colInfo.formatter = colAttr[ATTRIB_FORMAT];			
				}
				*/	
				_model.push(colInfo);
			}
			//console.log("model="+JSON.stringify(_model));
			//"txtField1=IDC10CODE,txtField2=ICD10NAME,"
			//cboFIELD=ICD10CODE:ICD10NAME
			var cbFunc=null;
			if(typeof _selfnc == "function") {
				cbFunc=_selfnc;
			}
			else {
				cbFunc=function(event, ui) {
					_self.showListCtl(_selfnc,ui.item);
			        return false;
			    };
			}
			var cbo_opt={
			    url: cbo_url,
			    debug: true,
			    width: _wd,
			    colModel: _model,
			    select: cbFunc
			};
			
			$("#"+cboId).attr("exttype","cbg");
//						console.log("#"+cboId+".exttype="+$("#"+cboId).attr("exttype"));
			$("#"+cboId).combogrid(cbo_opt);
		},
					
loadGridBySql: function (_gridSQL,___sqlParam){
//comboGrid_loadGridBySql	
//			console.log('_sqlParam='+JSON.stringify(___sqlParam));
			if(___sqlParam==undefined) ___sqlParam=[];
			var _data= {
			 	"func":"ajaxExecuteQueryPaging","fcode":jsonrpc.AjaxJson.fcode,
			 	"uuid":jsonrpc.AjaxJson.uuid,
			 	"fcode":jsonrpc.AjaxJson.fcode,
			 	"params":[_gridSQL],
			 	"options":___sqlParam
			 };
			var _postdata=JSON.stringify(_data);
			//console.log('_postdata='+_postdata);
			_postdata=encodeURIComponent(_postdata);
			//console.log('_postdata='+_postdata);
			return RestInfo.base_url+'?func=doComboGrid&postData='+_postdata;
		}


};
ComboUtil.init=ComboUtil.initComboGrid;
//--------- GridUtil ------------------------------------------------------------------------------------
if(!$.fn.fmatter) $.fn.fmatter={};
$.fn.fmatter.customAction = function(act) {
	var $tr = $(this).closest("tr.jqgrow"),
	rid = $tr.attr("id"),
	$id = $(this).closest("table.ui-jqgrid-btable").attr('id').replace(/_frozen([^_]*)$/,'$1'),
	$grid = $("#"+$id),
	$t = $grid[0],
	p = $t.p,
	cm = p.colModel[$.jgrid.getCellIndex(this)];
	$grid.trigger("CustomAction",[act,rid]);
};

$.fn.fmatter.EditRowAction = function(act) {
	var $tr = $(this).closest("tr.jqgrow"),
		rid = $tr.attr("id"),
		$id = $(this).closest("table.ui-jqgrid-btable").attr('id').replace(/_frozen([^_]*)$/,'$1'),
		$grid = $("#"+$id),
		$t = $grid[0],
		p = $t.p,
		cm = p.colModel[$.jgrid.getCellIndex(this)],
		$actionsDiv = cm.frozen ? $("tr#"+rid+" td:eq("+$.jgrid.getCellIndex(this)+") > div",$grid) :$(this).parent(),
		op = {
			extraparam: {}
		},
		saverow = function(rowid, res) {
			if($.isFunction(op.afterSave)) { op.afterSave.call($t, rowid, res); }
			$actionsDiv.find("div.ui-inline-edit,div.ui-inline-del").show();
			$actionsDiv.find("div.ui-inline-save,div.ui-inline-cancel").hide();
		},
		restorerow = function(rowid) {
			if($.isFunction(op.afterRestore)) { op.afterRestore.call($t, rowid); }
			$actionsDiv.find("div.ui-inline-edit,div.ui-inline-del").show();
			$actionsDiv.find("div.ui-inline-save,div.ui-inline-cancel").hide();
		};
		

	if (cm.formatoptions !== undefined) {
		op = $.extend(op,cm.formatoptions);
	}
	if (p.editOptions !== undefined) {
		op.editOptions = p.editOptions;
	}
	if (p.delOptions !== undefined) {
		op.delOptions = p.delOptions;
	}
	if ($tr.hasClass("jqgrid-new-row")){
		op.extraparam[p.prmNames.oper] = p.prmNames.addoper;
	}
	var actop = {
		keys: op.keys,
		oneditfunc: op.onEdit,
		successfunc: op.onSuccess,
		url: op.url,
		extraparam: op.extraparam,
		aftersavefunc: saverow,
		errorfunc: op.onError,
		afterrestorefunc: restorerow,
		restoreAfterError: op.restoreAfterError,
		mtype: op.mtype
	};
	switch(act)
	{
		case 'edit':
			console.log('editRow');
			$grid.trigger("EditRowAction",[act,rid]);
			$grid.jqGrid('editRow', rid, actop);
			$actionsDiv.find("div.ui-inline-edit,div.ui-inline-del").hide();
			$actionsDiv.find("div.ui-inline-save,div.ui-inline-cancel").show();
			//$grid.triggerHandler("jqGridAfterGridComplete");
			break;
		case 'save':
			if ($grid.jqGrid('saveRow', rid, actop)) {
				$grid.trigger("EditRowAction",[act,rid]);
				//$grid.jqGrid('restoreRow', rid, restorerow);
				$actionsDiv.find("div.ui-inline-edit,div.ui-inline-del").show();
				$actionsDiv.find("div.ui-inline-save,div.ui-inline-cancel").hide();
				$grid.triggerHandler("CustomActionCompleted",[act,rid]);
				//$grid.triggerHandler("jqGridAfterGridComplete");
			}
			break;
		case 'cancel' :
			$grid.jqGrid('restoreRow', rid, restorerow);
			$grid.trigger("EditRowAction",[act,rid]);
			$actionsDiv.find("div.ui-inline-edit,div.ui-inline-del").show();
			$actionsDiv.find("div.ui-inline-save,div.ui-inline-cancel").hide();
			//$grid.triggerHandler("jqGridAfterGridComplete");
			break;
		case 'del':
			//$grid.jqGrid('delGridRow', rid, op.delOptions);
			var rt=$grid.triggerHandler("CustomAction",[act,rid]);
			console.log('CustomAction rt='+rt);
			if(rt) {
				$grid.jqGrid('delRowData',rid);
				$grid.triggerHandler("CustomActionCompleted",[act,rid]);
			}
			break;
		case 'formedit':
			$grid.jqGrid('setSelection', rid);
			$grid.jqGrid('editGridRow', rid, op.editOptions);
			$grid.trigger("EditRowAction",[act,rid]);
			break;
	}
};
$.fn.fmatter.updownButton = function(cellval,opts) {
	var rowid=opts.rowId, str="",ocl;
	
	if(rowid === undefined || $.fmatter.isEmpty(rowid)) {return "";}

	ocl = "id='jUpButton_"+rowid+"' onclick=jQuery.fn.fmatter.customAction.call(this,'up'); onmouseover=jQuery(this).addClass('ui-state-hover'); onmouseout=jQuery(this).removeClass('ui-state-hover') ";
	str += "<div title='Lên' style='float:left;cursor:pointer;' class='ui-pg-div ui-inline-edit' "+ocl+"><span class='ui-icon ui-icon-circle-arrow-n'></span></div>";
	ocl = "id='jDownButton_"+rowid+"' onclick=jQuery.fn.fmatter.customAction.call(this,'down'); onmouseover=jQuery(this).addClass('ui-state-hover'); onmouseout=jQuery(this).removeClass('ui-state-hover'); ";
	str += "<div title='Xuống' style='float:left;margin-left:5px;' class='ui-pg-div ui-inline-del' "+ocl+"><span class='ui-icon ui-icon-circle-arrow-s'></span></div>";
	return "<div style='margin-left:8px;'>" + str + "</div>";
};

$.fn.fmatter.customButton = function(cellval,opts) {
	var op={keys:false, editbutton:false, delbutton:false, editformbutton: false},
		rowid=opts.rowId, str="",ocl;
	if(opts.colModel.formatoptions !== undefined) {
		op = $.extend(op,opts.colModel.formatoptions);
	}
	if(rowid === undefined || $.fmatter.isEmpty(rowid)) {return "";}
	if(op.editformbutton){
		ocl = "id='jEditButton_"+rowid+"' onclick=jQuery.fn.fmatter.EditRowAction.call(this,'formedit'); onmouseover=jQuery(this).addClass('ui-state-hover'); onmouseout=jQuery(this).removeClass('ui-state-hover'); ";
		str += "<div title='"+$.jgrid.nav.edittitle+"' style='float:left;cursor:pointer;' class='ui-pg-div ui-inline-edit' "+ocl+"><span class='ui-icon ui-icon-pencil'></span></div>";
	} else if(op.editbutton){
		console.log('customButton op.editbutton='+op.editbutton);
		ocl = "id='jEditButton_"+rowid+"' onclick=jQuery.fn.fmatter.EditRowAction.call(this,'edit'); onmouseover=jQuery(this).addClass('ui-state-hover'); onmouseout=jQuery(this).removeClass('ui-state-hover') ";
		str += "<div title='"+$.jgrid.nav.edittitle+"' style='float:left;cursor:pointer;' class='ui-pg-div ui-inline-edit' "+ocl+"><span class='ui-icon ui-icon-pencil'></span></div>";
	}
	if(op.delbutton) {
		console.log('customButton op.delbutton='+op.delbutton);
		ocl = "id='jDeleteButton_"+rowid+"' onclick=jQuery.fn.fmatter.EditRowAction.call(this,'del'); onmouseover=jQuery(this).addClass('ui-state-hover'); onmouseout=jQuery(this).removeClass('ui-state-hover'); ";
		str += "<div title='"+$.jgrid.nav.deltitle+"' style='float:left;margin-left:5px;' class='ui-pg-div ui-inline-del' "+ocl+"><span class='ui-icon ui-icon-trash'></span></div>";
	}
	ocl = "id='jSaveButton_"+rowid+"' onclick=jQuery.fn.fmatter.EditRowAction.call(this,'save'); onmouseover=jQuery(this).addClass('ui-state-hover'); onmouseout=jQuery(this).removeClass('ui-state-hover'); ";
	str += "<div title='"+$.jgrid.edit.bSubmit+"' style='float:left;display:none' class='ui-pg-div ui-inline-save' "+ocl+"><span class='ui-icon ui-icon-disk'></span></div>";
	ocl = "id='jCancelButton_"+rowid+"' onclick=jQuery.fn.fmatter.EditRowAction.call(this,'cancel'); onmouseover=jQuery(this).addClass('ui-state-hover'); onmouseout=jQuery(this).removeClass('ui-state-hover'); ";
	str += "<div title='"+$.jgrid.edit.bCancel+"' style='float:left;display:none;margin-left:5px;' class='ui-pg-div ui-inline-cancel' "+ocl+"><span class='ui-icon ui-icon-cancel'></span></div>";
	return "<div style='margin-left:8px;'>" + str + "</div>";
};
//--------- TableUtil -------------------------------------------------------------------------------------

TableMgr=function() {
	this.load=doLoad;
	this._container;
	var _self=this;
	this.opts={
			"ctlId":"",
			"multiSelect":true,
			"clickFunc":"",
			"keyCol":"",
			"cols":"",
			"sql":"",
			"par":"",
			"maxRow":10,
	};
	function doLoad(ctlId,multiSelect,cols,keyCol,sql,par,_mr,clickFunc) {

		if(par==undefined) par=[];
		this.opts.ctlId=ctlId;
		this.opts.multiSelect=multiSelect;
		this.opts.clickFunc=clickFunc;
		this.opts.keyCol=keyCol;
		this.opts.cols=cols;
		this.opts.sql=sql;
		this.opts.par=par;
		this.opts.maxRow=_mr;
		var _html = '';
		_html+='<table class="table-result">';
		_html+='<thead>';
		if(multiSelect){
			_html+='<th>';
			_html+='<div class="check-action">';
			_html+='<input type="checkbox" class="check" id="chk_'+ctlId+'">';
			_html+='<span class="name"></span>';
			_html+='</div>';
			_html+='</th>';
		}
		//var _hdr=hdr.split(",")
		for(var i=0;i<cols.length;i++){
			_html+='<th>'+cols[i].title+'</th>';
		}
		_html+='</thead>';
		_html+='<tbody>';
		
		_html+='</tbody>';
		_html+='</table>';
		$('#'+ctlId).html(_html);
		$('#chk_'+ctlId).click(function(){
		      if ($('#chk_'+ctlId).is(":checked")) {
		    	  $('#'+ctlId+' tbody').find("input[type=checkbox]").prop("checked", true);
		      } else {
		        $('#'+ctlId+' tbody').find("input[type=checkbox]").prop("checked", false);
		      }
		    });
	
	}
	this.clearGrid=function (){
		var _self=this;
		var gridId=_self.opts.ctlId;
		$('#'+gridId).html('');
//		$('#'+gridId+'-pager').twbsPagination('destroy');
		$('#'+gridId+'-pager').html('');
		
	}
	
	this.loadGridPage=function (_pg, _fisrt_load){
		//console.log('_sqlParam='+JSON.stringify(___sqlParam));
		console.log('loadGridBySqlPage_pg='+_pg);
		//jqGrid_loadGridBySqlPage("grdChuyenKhoa",lookup_sql,sql_par);
		var _self=this;
		var gridId=_self.opts.ctlId;
		var _gridSQL=_self.opts.sql;
		console.log('loadGridPage_gridSQL='+_gridSQL);
		var _sqlParam=_self.opts.par;
		var _mr=_self.opts.maxRow;
		_self.opts.curPage=_pg;
		var $grid = $("#"+gridId);
		
		var _postdata;
		
		var _data=jsonrpc.AjaxJson.ajaxExecuteQueryP(_gridSQL, _sqlParam,_pg,_mr);
		//console.log('_data='+_data);
		var data = $.parseJSON(_data);
		var _html='';
		
		for(var i=0;i<data.rows.length;i++){
			var _key=data.rows[i][this.opts.keyCol];
			_html+='<tr>';
			if(this.opts.multiSelect){
				_html+='<td>';
				_html+='<div class="check-action">';
				_html+='<input type="checkbox" class="check" value="'+_key+'" onclick="'+this.opts.clickFunc+'('+_key+')">';
				_html+='<span class="name"></span>';
				_html+='</div>';
				_html+='</td>';
			}
			var _cols=this.opts.cols;
			for(j=0;j<_cols.length;j++){
				var _val=data.rows[i][_cols[j].field];
				if(_cols[j].formater) {
					_html+='<td>'+_cols[j].formater(_val,data.rows[i],j)+'</td>';
				}
				else {
					_html+='<td>'+data.rows[i][_cols[j].field]+'</td>';
				}
			}
			_html+='</tr>';
		}
		
		$('#'+gridId).find("tbody").html(_html);

		if(_fisrt_load) {
			$('#'+gridId+'-pager').empty();
			$('#'+gridId+'-pager').removeData("twbs-pagination");
			$('#'+gridId+'-pager').unbind("page");
		}
		$('#'+gridId+'-pager').twbsPagination({
			  totalPages: data.total,
			  visiblePages: 5,
			  currentPage: data.pages,
			  prevText: '<span aria-hidden="true">&laquo;</span>',
		      nextText: '<span aria-hidden="true">&raquo;</span>',
			  onPageClick: function (event, page) {
				  //$('#page-content').text('Page ' + page);
				  console.log('onPageClick='+gridId+' p='+page);
				  if(_self.opts.curPage!=page) {
					  _self.loadGridPage(page);
				  }
			  }
		});
	}
}
var TableUtil={
		opts:{},
		init:function (ctlId,multiSelect,cols,keyCol,sql,par,_mr,clickFunc) {
			if(par==undefined) par=[];
			this.opts.ctlId=ctlId;
			this.opts.multiSelect=multiSelect;
			this.opts.clickFunc=clickFunc;
			this.opts.keyCol=keyCol;
			this.opts.cols=cols;
			this.opts.sql=sql;
			this.opts.par=par;
			this.opts.maxRow=_mr;
			var _html = '';
			_html+='<table class="table-result">';
			_html+='<thead>';
			if(multiSelect){
				_html+='<th>';
				_html+='<div class="check-action">';
				_html+='<input type="checkbox" class="check" id="chk_'+ctlId+'">';
				_html+='<span class="name"></span>';
				_html+='</div>';
				_html+='</th>';
			}
			//var _hdr=hdr.split(",")
			for(var i=0;i<cols.length;i++){
				_html+='<th>'+cols[i].title+'</th>';
			}
			_html+='</thead>';
			_html+='<tbody>';
			/*
			for(var i=0;i<data.length;i++){
				var _key=data[i][keyCol];
				_html+='<tr>';
				if(multiSelect){
					_html+='<td>';
					_html+='<div class="check-action">';
					_html+='<input type="checkbox" class="check" value="'+_key+'" onclick="'+clickFunc+'('+_key+')">';
					_html+='<span class="name"></span>';
					_html+='</div>';
					_html+='</td>';
				}
				for(j=0;j<col.length;j++){
					_html+='<td>'+data[i][col[j]]+'</td>';
				}
				_html+='</tr>';
			}
			*/
			_html+='</tbody>';
			_html+='</table>';
			$('#'+ctlId).html(_html);
			$('#chk_'+ctlId).click(function(){
			      if ($('#chk_'+ctlId).is(":checked")) {
			    	  $('#'+ctlId+' tbody').find("input[type=checkbox]").prop("checked", true);
			      } else {
			        $('#'+ctlId+' tbody').find("input[type=checkbox]").prop("checked", false);
			      }
			    });
		}
	,
	clearGrid: function (ctlId){
		$('#'+ctlId).html('');
		$('#'+ctlId+'-pager').html('');
	}
	,
	loadGridPage: function (_pg){
		//console.log('_sqlParam='+JSON.stringify(___sqlParam));
		console.log('loadGridBySqlPage_pg='+_pg);
		//jqGrid_loadGridBySqlPage("grdChuyenKhoa",lookup_sql,sql_par);
		var _self=this;
		var gridId=_self.opts.ctlId;
		var _gridSQL=_self.opts.sql;
		console.log('loadGridPage_gridSQL='+_gridSQL);
		var _sqlParam=_self.opts.par;
		var _mr=_self.opts.maxRow;
		_self.opts.curPage=_pg;
		var $grid = $("#"+gridId);
		
		var _postdata;
		/*
			_postdata= {
			 	"func":"ajaxExecuteQueryPaging","fcode":jsonrpc.AjaxJson.fcode,
			 	"uuid":jsonrpc.AjaxJson.uuid,
			 	"params":[RSUtil.encode(_gridSQL)],
			 	"options":_sqlParam
			 };	
			var _querydata=JSON.stringify(_postdata);
			console.log('_postdata='+_postdata);
			_querydata=encodeURIComponent(_querydata);
			_url=RestInfo.base_url+'?postData='+_querydata+'&page='+_pg+'&rows='+_mr;
			//console.log('_url='+_url);
			rt=$.get(_url);
		*/	
		var _data=jsonrpc.AjaxJson.ajaxExecuteQueryP(_gridSQL, _sqlParam,_pg,_mr);
		//console.log('_data='+_data);
		var data = $.parseJSON(_data);
		var _html='';
		
		for(var i=0;i<data.rows.length;i++){
			var _key=data.rows[i][this.opts.keyCol];
			_html+='<tr>';
			if(this.opts.multiSelect){
				_html+='<td>';
				_html+='<div class="check-action">';
				_html+='<input type="checkbox" class="check" value="'+_key+'" onclick="'+this.opts.clickFunc+'('+_key+')">';
				_html+='<span class="name"></span>';
				_html+='</div>';
				_html+='</td>';
			}
			var _cols=this.opts.cols;
			for(j=0;j<_cols.length;j++){
				var _val=data.rows[i][_cols[j].field];
				if(_cols[j].formater) {
					_html+='<td>'+_cols[j].formater(_val,data.rows[i],j)+'</td>';
				}
				else {
					_html+='<td>'+data.rows[i][_cols[j].field]+'</td>';
				}
			}
			_html+='</tr>';
		}
		
		$('#'+gridId).find("tbody").html(_html);
		/*
		var pg_html='';
		pg_html+='<ul class="pagination">';
		pg_html+='	<li><a href="#" class="fa fa-angle-left"></a></li>';
		pg_html+='	<li class="active"><a href="#">1</a></li>';
		pg_html+='	<li><a href="#">2</a></li>';
		pg_html+='	<li><a href="#">3</a></li>';
		pg_html+='	<li><a href="#" class="fa fa-angle-right"></a></li>';
		pg_html+='</ul>';
		//<span class="fa fa-angle-right"></span>
		*/
		$('#'+gridId+'-pager').twbsPagination({
			  totalPages: data.total,
			  visiblePages: 5,
			  currentPage: data.pages,
			  prevText: '<span aria-hidden="true">&laquo;</span>',
		      nextText: '<span aria-hidden="true">&raquo;</span>',
			  onPageClick: function (event, page) {
				  //$('#page-content').text('Page ' + page);
				  console.log('onPageClick='+gridId+' p='+page);
				  if(_self.opts.curPage!=page) {
					  TableUtil.loadGridPage(page);
				  }
			  }
		});
	}
	}
//--------- GridUtil --------------------------------------------------------------------------------------
var GridUtil={
fm:{
	iconMap: {
		'1':'cancel',
		'2':'trash'
	},
	iconFormat:function(cellvalue, options, rowObject ) {
		//console.log('iconFormat=');
		if(cellvalue) {
			return '<i class="ui-icon ui-icon-'+ GridUtil.fm.iconMap[cellvalue] +'"></i>';
		}
		else {
			return '<i class="ui-icon ui-icon-circle-check"></i>';
		}
	},  
	imageMap: {
		'1':'icon_share.png',
		'2':'icon_share.png'
	},
	imageFormat:function(cellvalue, options, rowObject ) {
		//console.log('imageFormat=');
		if(cellvalue) {
			return '<img src="../common/img/'+ GridUtil.fm.imageMap[cellvalue] +'"/>';
		}
		else {
			return '<img src="../common/img/icon_share.png" style="width:16px;height:16px"/>';
		}
	}
},
groupHeader: function (gridId,colSpan,hdrInfo) {
	//jqGird_XXXX()
			//name,3,caption
			var ATTRIB_NAME=0;
			var ATTRIB_NAME=1;
			var ATTRIB_WIDTH=2;
			var arHdr = hdrInfo.split(";");
			var _ghdr=[];
			for(var j = 0;j<arHdr.length;j++) {
				var colAttr=arHdr[j].split(",");
				var colInfo=new Object();
				colInfo.startColumnName=colAttr[0];
				colInfo.numberOfColumns=colAttr[1];
				colInfo.titleText=colAttr[2];
				_ghdr.push(colInfo);
			}
			
			$("#"+gridId).jqGrid('setGroupHeaders', {
				  useColSpanStyle: colSpan, 
				  groupHeaders:_ghdr
			});
		},
buildOption: function (gridId,_width,_height,_caption,_multiselect,hdrInfo,_shrinkToFit,_keyField) {
//http://stackoverflow.com/questions/5385239/jqgrid-how-to-lose-focus-when-i-click-outside-the-grid-or-anywhere-else-for-th/21906387#21906387	
			var ATTRIB_LABEL=0;
			var ATTRIB_NAME=1;
			var ATTRIB_WIDTH=2;
			var ATTRIB_FORMAT=3;
			var ATTRIB_HIDDEN=4;
			var ATTRIB_ALIGN=5;	
			if(!_shrinkToFit) shrinkToFit=false; 
			//label,name,width,format,hidden,align
			//hdrInfo="ICD,icd,100,0,f,l;Mô tả bệnh lý,mo_ta_benh_ly,400,0,f,l";
			//hdrInfo="ICD,Mô tả bệnh lý;100,400;0,0;t,f,l,l";
			var arHdr = hdrInfo.split(";");
			var _model=[];
			var _cellEdit=0;
			for(var j = 0;j<arHdr.length;j++) {
				
				var colAttr=arHdr[j].split(",");
				var colInfo=new Object();
				colInfo.label=colAttr[ATTRIB_LABEL];
				colInfo.name=colAttr[ATTRIB_NAME];
				colInfo.index=colAttr[ATTRIB_NAME];
				colInfo.width=colAttr[ATTRIB_WIDTH];				
				if(_keyField && colInfo.name==_keyField) {					
					colInfo.key=true;
				}
				if(colAttr[ATTRIB_HIDDEN]=="ns") {
					colInfo.search=false;
				}
				else if(colAttr[ATTRIB_HIDDEN]=="e") {
					colInfo.editable=true;
					colInfo.edittype='text';
					_cellEdit++;
				}
				else if(colAttr[ATTRIB_HIDDEN]=="t") {
					colInfo.hidden=true;
				}
				
				var _align='l';
				var _sort='n';
				if(colAttr[ATTRIB_ALIGN]) {
					var align_sort=colAttr[ATTRIB_ALIGN].split('!');//lrc|ifsdn
					_align=align_sort[0];
					_sort='n';
					if(align_sort.length>1) {
						_sort=align_sort[1];
					}
				}
				console.log('_align='+_align+' _sort='+_sort);
				if(_align=="l") {
					colInfo.align="left";
				}
				else if(_align=="r") {
					colInfo.align="right";
				}
				else if(_align=="c") {
					colInfo.align="center";
				}
				
				if(_sort=="n") {
					colInfo.sortable=false;
					colInfo.sorttype="";
				}
				else if(_sort=="i") {
					colInfo.sortable=true;
					colInfo.sorttype="int";
				}
				else if(_sort=="f") {
					colInfo.sortable=true;
					colInfo.sorttype="float";
				}
				else if(_sort=="d") {
					colInfo.sortable=true;
					colInfo.sorttype="date";
				}
				else if(_sort=="s") {
					colInfo.sortable=true;
					colInfo.sorttype="text";
				}
				
				var ruleRegex=/^([aed|]+)$/;
				//if (colAttr[ATTRIB_FORMAT].indexOf('a')>0||colAttr[ATTRIB_FORMAT].indexOf('e')>0||colAttr[ATTRIB_FORMAT].indexOf('d')>0) {			
				if (ruleRegex.test(colAttr[ATTRIB_FORMAT])) {
					console.log('customButton '+colAttr[ATTRIB_FORMAT]);
					//colInfo.formatter = 'actions';
					colInfo.formatter = 'customButton';
					colInfo.search=false;
					colInfo.formatoptions={keys: true, editbutton:false,delbutton:false };
					if(colAttr[ATTRIB_FORMAT].indexOf('a')>=0) {
						colInfo.formatoptions.addbutton=true;
					}
					if(colAttr[ATTRIB_FORMAT].indexOf('e')>=0) {
						colInfo.formatoptions.editbutton=true;
					}
					if(colAttr[ATTRIB_FORMAT].indexOf('d')>=0) {
						colInfo.formatoptions.delbutton=true;
					}
					
				}
				else if(colAttr[ATTRIB_FORMAT]=="ico") {
					console.log('colAttr[ATTRIB_FORMAT]='+colAttr[ATTRIB_FORMAT]);
					colInfo.formatter = GridUtil.fm.iconFormat;
					colInfo.search=false;
				}
				else if(colAttr[ATTRIB_FORMAT]=="img") {
					console.log('colAttr[ATTRIB_FORMAT]='+colAttr[ATTRIB_FORMAT]);
					colInfo.formatter = GridUtil.fm.imageFormat;
					colInfo.search=false;
				}
				else if(colAttr[ATTRIB_FORMAT].startsWith("udb")) {
					//button=btn[up:down]
					colInfo.search=false;
					
					colInfo.formatter='updownButton';
				}
				else if(colAttr[ATTRIB_FORMAT]=="b") {
					//button
					colInfo.search=false;
					colInfo.formatter=function(cellvalue, options, rowObject){
						var edit = "<input type='button' value='Edit' onclick=\"$('#'"+gridId+").editRow('" + options.rowId + "');\"  />"; 
						return edit;
					};
				}
				else if (colAttr[ATTRIB_FORMAT] && colAttr[ATTRIB_FORMAT] != "0") {			
					colInfo.formatter = colAttr[ATTRIB_FORMAT];			
				}
				/*
				for(var i = 1;i<colAttr.length;i++) {
					
					
				}
				*/
				_model.push(colInfo);
				
			}
			console.log("_height="+_height+" width="+_width);
			var gr_opt={
		        //url: '../RestService?postData='+_postdata,
				formatter:  jqGrid_formater,
		        datatype: "local",
		        height: _height,
		        width: _width,
		        //width: null,
		        autowidth: true,
		        multiselect: _multiselect,
		        colModel: _model,
		        rowNum: 20,
		        rowList: [5,10,20,30,50],
		        ignoreCase: true,
		        pager: '#pager_'+gridId,
		        viewrecords: true,
		        rownumbers: true,
		        caption: _caption,
		        loadonce: false,
		        shrinkToFit:_shrinkToFit,
		        //cellEdit:_cellEdit,
		        cellsubmit:'clientArray',
		        editurl:'clientArray',
		        jsonReader : {
		            root:"rows",
		            page: "page",
		            total: "total",
		            records: "records",
		            repeatitems: false 
		         },
		         loadComplete : function () {
				     //var gridParentWidth = $('#gbox_' + gridId).parent().width();
		        	 
		        	 //var _parentNode = document.getElementById('gbox_' + gridId).parentNode;
		        	 //var gridParentWidth=_parentNode.offsetWidth;
		        	 $(this).find(">tbody>tr.jqgrow:odd>td").addClass("jqgrow_odd");
		        	 $(this).find(">tbody>tr.jqgrow:even>td").addClass("jqgrow_even");
				 },
				 onSelectRow: function(rowid) {
					 //var _self=this;
					 //var grid=$(this);
					 //GridUtil.markRow(gridId,rowid);
					 //var row = $(this).getLocalRow(rowid);
					    // do something with row
				},
				
		         ondblClickRow: function(rowId,iRow, iCol, e) {
		        	 //console.log('ondblClickRow='+rowid);
		        	 //if(_cellEdit)	$(this).jqGrid('editGridRow', rowid);
		        	 //this.options.editRID=rowid;
		        	 var grid=$(this);
		        	 //GridUtil.unmarkRow(gridId,rowId);
		        	 if(_cellEdit>0){
		        		 //$(this).jqGrid('editRow', rowid);
		        		    var lastSel=grid.attr("lastSel");
		        		    if(lastSel) {
		        		    	if(rowId && rowId!==lastSel){ //lastSel is a global variable
		        		    		grid.saveRow(lastSel); 
		        		    		//lastSel=rowId; 
		        		    	}        
		        		    }
		        		    grid.attr("lastSel",rowId);
		        		    grid.jqGrid('resetSelection');   
		        		    grid.jqGrid('editRow', rowId, true, null, null, 'clientArray');
		        	        
	        			   //grid.jqGrid('editRow', rowid, true);
		        		  if(_cellEdit==1) {
		        			  $("input, select", e.target).focus().blur(function() {
		        				  grid.saveRow(rowId); 
		        			  });
		        			  
		        		  }
		        
	        			  return;
		        	 }
				}
		    };
				
			return gr_opt;
		},
		setEditRow:function(gridId,rowid) {
			$("#"+gridId).jqGrid("editRow", rowid, { keys: true
				,aftersavefunc: function (rowid, response) { 
					console.log('after save'); 
					var grid=$("#"+gridId);
					var rids = grid.jqGrid('getDataIDs');
			    	var iRow = grid.getInd(rowid);
			    	var nextRowId=rids[iRow-1];
			    	for(var i1=0;i1<rids.length;i1++) {
			    		if(rowid==rids[i1]) {
			    			if(i1<rids.length-1) 
			    				nextRowId=rids[i1+1];
			    			else
			    				nextRowId=null;
			    		}
			    	}
			    	console.log('GIATRI_KETQUA iRow='+iRow);
    				
    				if(nextRowId)
    					GridUtil.setEditRow(gridId,nextRowId);
    				else
    					console.log('last row'); 
				}
			    ,errorfunc: function (rowid, response) { console.log('...we have a problem'); }  	
			});
		},
addExcelButton:function(gridId,_btnName,_isClient) {
	var _self=this;
	$("#"+gridId).navButtonAdd('#pager_'+gridId,{
	   caption:_btnName, 
	   buttonicon:"ui-icon-contact", 
	   onClickButton: function() {	     //console.log("jqGrid_export="+gridId);
		   _self.exportExcel(gridId,_isClient);
	   }, 
	   position:"last"
	});
},		
init: function (gridId,_width,_height,_caption,_multiselect,_hdrInfo,_shrinkToFit,grd_opt){
	//GridUtil.init("grdDanhSachPK","450px","200px","",false,"PHONGID,PHONGID,0,0,t,l;DANH SÁCH PHÒNG KHÁM,ORG_NAME,400,0,f,l", false, { rowList: [200, 300, 500, 1000, 2000]});
	
			//_gridHeader= "Mã thuốc,MA_THUOC,20,0,f,l;Tên thuốc,TEN_THUOC,50,0,f,l;Hoạt chất,HOAT_CHAT,20,0,f,l;ĐV tính,DONVI_TINH,20,0,f,l;Đường dùng,DUONG_DUNG,20,0,f,l;Giá,GIA_THUOC,20,0,f,l;Mã BYT,MA_BYT,20,0,f,l";
			//jqGrid_init("gridThuoc","600","100%","Danh mục thuốc",true,_gridHeader);
			//_gridHeader = 
				//ten_cot,
				//ten_db_column,
				//do_rong_cot,
				//format: mac dinh = 0, chua dung
				//hidden column: t=hidden, f=show
				//align: l=left,r=right,c=center
			var _self=this;
			//console.log("gridId="+gridId+" 1_height="+_height);
			var hdrInfo='';
			var hdrGroupRow='';
			var hdr_ar=_hdrInfo.split('!');
			hdrInfo=hdr_ar[0];
			if(hdr_ar.length>1) {
				hdrGroupRow=hdr_ar[1];
			}
			var _keyField='';
			if(grd_opt && grd_opt.keyField) {
				_keyField=grd_opt.keyField;
			}			
			var _gr_opt=_self.buildOption(gridId,_width,_height,_caption,_multiselect,hdrInfo,_shrinkToFit,_keyField);
			//console.log("2_height="+_height);
			//console.log('_gr_opt='+JSON.stringify(_gr_opt));
			//$("#grdDanhSachPK").jqGrid('setGridParam', { rowList: [200, 300, 500, 1000, 2000]} );
			//console.log('xxxgrd_opt='+gridId+":"+JSON.stringify(grd_opt));
			if(grd_opt) {
				
				_gr_opt=$.extend({},_gr_opt,grd_opt);
			}
			
			//console.log('111_gr_opt='+JSON.stringify(_gr_opt));
			$("#"+gridId).jqGrid(_gr_opt);			
			if(hdrGroupRow) {				
				GridUtil.groupHeader(gridId,true,hdrGroupRow);
			}			
			$("#"+gridId).jqGrid('navGrid', '#pager_'+gridId, {search: false, edit: false, add: false, del: false});
			//_self.addExcelButton(gridId,"Excel",true);			
			
			if(_height) { 
				if(typeof _height!="string") {
					_height=_height+"px !important";
				}
				else if(!_height.endsWith("px")){
					_height=_height+"px !important";
				}
				else {
					_height=_height+" !important";
				}
			}
			
			$('#gview_'+gridId).find('.ui-jqgrid-bdiv').attr("style","height: "+_height);
			 /*
			 var _parent=$('#gbox_' + gridId).parent();
	       	 while(_parent && _parent.width()==0) {
	       		 _parent=_parent.parent();
	       	 }
			 $('#' + gridId).jqGrid('setGridWidth',_parent.width());
			 */
			if(typeof _width == "string" && _width.endsWith("%")) {
				var wdP=_width.substring(0,_width.length-1);
				_self.setWidthPercent(gridId,parseInt(wdP));
			}
			else {
				console.log(gridId+' setGridWidth='+_width);
				$("#"+gridId).jqGrid('setGridWidth',_width);
			}
			//$('.ui-jqgrid-bdiv').height(_height+" !important");
			//$('.ui-jqgrid-bdiv').style('height', _height, 'important');
			
			//console.log('height='+_height+" !important");
		    $("#"+gridId).jqGrid('filterToolbar', {ignoreCase: true, stringResult: true, searchOnEnter: false, defaultSearch: "cn"});
			//$('#list').jqGrid('setGridParam', { onSelectRow: function(id){ alert(id); } } );
		    
		   // $('#gview_'+gridId).find('.ui-jqgrid-bdiv').attr('style', 'height: '+_height+' !important;width: '+_width+' !important');
		   // $('#gbox_'+gridId).attr('style', 'height: '+_height+' !important;width: '+_width+' !important');
		   // $('#gview_'+gridId).attr('style', 'height: '+_height+' !important;width: '+_width+' !important');
		    
		   // $('#gview_'+gridId).find('.ui-jqgrid-hbox').attr('style', 'width: '+_width+' !important');
		    
		    $('th[role="columnheader"] > div').css('padding','2px 0');
			$('td.ui-search-input').each(function(i,v) {
				var td = $(v);
				var td_clear = td.next();
				var search_input = td.find('input');
				var close_link = td_clear.find('a');
				search_input.addClass('ui-input-search');
				close_link.addClass('ui-clear-search');
				td.append(close_link);
				td_clear.remove();
			});
			return $("#"+gridId);
		},
		setWidthPercent: function (gridId,_percent) {
			var _parent=$('#gbox_' + gridId).parent();
	       	 while(_parent && _parent.width()==0) {
	       		 _parent=_parent.parent();
	       	 }
	       	 var gridParentWidth=_parent.width();
	       	 if(gridParentWidth>$('.container').width()) {
	       		gridParentWidth=$('.container').width();
	       	 }
	       	 //console.log('setWidthP.gridParentWidth='+_parent.width()+'='+gridParentWidth);
	       	 //console.log('setWidthP.container='+$('.container').width());
			 $('#' + gridId).jqGrid('setGridWidth',gridParentWidth * _percent/100);
		},

initGroup: function (gridId,_width,_height,_caption,_multiselect,_group,hdrInfo,_shrinkToFit,grd_opt){
			//var _gridHeader = "manhom,MANHOMBHYT,0,0,t,l;dichvuid,DICHVUID,0,0,t,l;Tên DV,TENDICHVU,250,0,f,l;Giá BH,GIABHYT,60,0,f,l;Giá ND,GIANHANDAN,60,0,f,l;Giá YC,GIADICHVU,60,0,f,l";
			//var _group={
				//groupField : ['MANHOMBHYT'],
				//groupColumnShow : [false],
				//groupText : ['<b>{0}</b>']
		    //};
			//jqGrid_initGroup("grdXetNghiem","300","100%","",true,_group,_gridHeader);
			//_gridHeader = 
				//ten_cot,
				//ten_db_column,
				//do_rong_cot,
				//format: mac dinh = 0, chua dung
				//hidden column: t=hidden, f=show
				//align: l=left,r=right,c=center
			//_group = 
				//groupField: ten cot tao nhom
				//groupColumnShow: hien thi cot group
				//groupText: {0}=Ten nhom, {1}=so thu tu
			var _self=this;
			
			var hdrInfo='';
			var hdrGroupRow='';
			var hdr_ar=_hdrInfo.split('!');
			hdrInfo=hdr_ar[0];
			if(hdr_ar.length>1) {
				hdrGroupRow=hdr_ar[1];
			}
			
			var _keyField='';
			if(grd_opt && grd_opt.keyField) {
				_keyField=grd_opt.keyField;
			}			
			var _gr_opt=this.buildOption(gridId,_width,_height,_caption,_multiselect,hdrInfo,_shrinkToFit,_keyField);
			_gr_opt.grouping=true;
			_gr_opt.groupingView=_group;
			if(grd_opt) {
				
				_gr_opt=$.extend({},_gr_opt,grd_opt);
			}
			$("#"+gridId).jqGrid(_gr_opt);
			if(hdrGroupRow) {
				GridUtil.groupHeader(gridId,true,hdrGroupRow);
			}
			$("#"+gridId).jqGrid('navGrid', '#pager_'+gridId, {edit: false, add: false, del: false});
		    $("#"+gridId).jqGrid('filterToolbar', {ignoreCase: true, stringResult: true, searchOnEnter: false, defaultSearch: "cn"});
		    if(_height) { 
				if(typeof _height!="string") {
					_height=_height+"px !important";
				}
				else if(!_height.endsWith("px")){
					_height=_height+"px !important";
				}
				else {
					_height=_height+" !important";
				}
			}
			
			$('#gview_'+gridId).find('.ui-jqgrid-bdiv').attr("style","height: "+_height);
			 /*
			 var _parent=$('#gbox_' + gridId).parent();
	       	 while(_parent && _parent.width()==0) {
	       		 _parent=_parent.parent();
	       	 }
			 $('#' + gridId).jqGrid('setGridWidth',_parent.width());
			 */
			if(typeof _width == "string" && _width.endsWith("%")) {
				var wdP=_width.substring(0,_width.length-1);
				_self.setWidthPercent(gridId,parseInt(wdP));
			}
			else {
				console.log(gridId+' setGridWidth='+_width);
				$("#"+gridId).jqGrid('setGridWidth',_width);
			}
			//$('#list').jqGrid('setGridParam', { onSelectRow: function(id){ alert(id); } } );
			$('th[role="columnheader"] > div').css('padding','2px 0');
			$('td.ui-search-input').each(function(i,v) {
				var td = $(v);
				var td_clear = td.next();
				var search_input = td.find('input');
				var close_link = td_clear.find('a');
				search_input.addClass('ui-input-search');
				close_link.addClass('ui-clear-search');
				td.append(close_link);
				td_clear.remove();
			});
			return $("#"+gridId);
		},
unmarkAll: function (gridId) {		
			//$('#'+gridId).jqGrid('setGridParam', { rowList: [20, 30, 50, 100, 200]} );
			//var _self=this;
			var marked_list=$('#'+gridId).attr("marked");
			var marked=[];
			if(marked_list) {
				marked=marked_list.split(',');
			}
			for(var i1=0;i1<marked.length;i1++) {
				var rowid=marked[i1];
				if(rowid) {
					var _color='#FFFFFF';
					//_self.setRowData(rowid, false, {'background-color':_color});
					console.log('unmarkRow rowid='+rowid+'_color='+_color);
					//$('#'+gridId).jqGrid('setRowData', rowid, false,  {'background-color':_color} );
					$('#'+gridId).find("tr[id='" + rowid + "']").find('td').each(function(index, element) {
				        //$(element).css({'background-color':_color});
						//$(element).removeClass("markedRow");

							$(element).removeClass(function (_, cl) { 
								return cl.split(' ').filter(function (c) {
									var clsName="markedRow";
									return c.substr(0, clsName.length) === clsName; 
								}).join(' '); 
							});
				    });
					
				}
			}
			$('#'+gridId).attr("marked",'');
	},
unmarkRow: function (gridId,_rowid) {		
		//$('#'+gridId).jqGrid('setGridParam', { rowList: [20, 30, 50, 100, 200]} );
		//var _self=this;
		var marked_list=$('#'+gridId).attr("marked");
		console.log('unmarkRow marked_list='+marked_list);
		var marked=[];
		if(marked_list) {
			marked=marked_list.split(',');
		}
		for(var i1=0;i1<marked.length;i1++) {
			var rowid=marked[i1];
			if(rowid==_rowid) {
				var _color='#FFFFFF';
				//_self.setRowData(rowid, false, {'background-color':_color});
				console.log('unmarkRow rowid='+rowid+'_color='+_color);
				//$('#'+gridId).jqGrid('setRowData', rowid, false,  {'background-color':_color} );
				$('#'+gridId).find("tr[id='" + rowid + "']").find('td').each(function(index, element) {
			        //$(element).css({'background-color':_color});
					//$(element).removeClass("markedRow");

					$(element).removeClass(function (_, cl) { 
						return cl.split(' ').filter(function (c) {
							var clsName="markedRow";
							return c.substr(0, clsName.length) === clsName; 
						}).join(' '); 
					});
			    });
				marked.splice(i1,1);
				i1--;
			}
		}
		$('#'+gridId).attr("marked",marked.join(','));
},	
markRow: function (gridId,rowid,_colorClass) {		
		//$('#'+gridId).jqGrid('setGridParam', { rowList: [20, 30, 50, 100, 200]} );
		//var _self=this;
		//this.unmarkAll(gridId);
		var marked_list=$('#'+gridId).attr("marked");
		var marked=[];
		if(marked_list) {
			marked=marked_list.split(',');
		}
		//if(!_color) _color='#FF6F6F';
		if(!_colorClass) _colorClass='markedRow';
		//_self.setRowData(rowid, false, {'background-color':_color});
		console.log('markRow rowid='+rowid+'_colorClass='+_colorClass);
		//$('#'+gridId).jqGrid('setRowData', rowid, false,  {'background-color':_color} );
		$('#'+gridId).find("tr[id='" + rowid + "']").find('td').each(function(index, element) {
	        //$(element).css({'background-color':_color});
			$(element).addClass(_colorClass);
	    });
		marked.push(rowid);
		$('#'+gridId).attr("marked",marked.join(','));
},
getMarked: function (gridId) {		
	//$('#'+gridId).jqGrid('setGridParam', { rowList: [20, 30, 50, 100, 200]} );
	//var _self=this;
	var marked_list=$('#'+gridId).attr("marked");
	var marked=[];
	if(marked_list) {
		marked=marked_list.split(',');
	}
	return marked;
},
fetchGridData: function (gridId,jsonData) {
			//$("#"+gridId).setGridParam({datatype: 'json'}); 
			// show loading message
			$("#"+gridId)[0].grid.beginReq();
			$("#"+gridId).jqGrid('setGridParam', { data: jsonData});
			// hide the show message
			$("#"+gridId)[0].grid.endReq();
			// refresh the grid
			$("#"+gridId).setGridParam({datatype: 'local'}); 
			$("#"+gridId).trigger('reloadGrid');
			
		},
		//$("#listDichVu").jqGrid('setGridParam', {datatype: 'json', url: 'DanhSachDichVu?trangthai=' + $("#trangthai").val()}).trigger('reloadGrid');
loadGridBySqlPage: function (gridId,_gridSQL,_sqlParam,callback){
			//console.log('_sqlParam='+JSON.stringify(___sqlParam));
			//jqGrid_loadGridBySqlPage("grdChuyenKhoa",lookup_sql,sql_par);
			var $grid = $("#"+gridId);
			var loadonce = $grid.getGridParam("loadonce");	
			if(_sqlParam==undefined) _sqlParam=[];
			var _postdata;
			$("#"+gridId).jqGrid("clearGridData", true);
			// Trường hợp loadonce == true thì lấy tất cả dữ liệu về
			if (loadonce != true) {
				//loadonce=false
				_postdata= {
				 	"func":"ajaxExecuteQueryPaging","fcode":jsonrpc.AjaxJson.fcode,
				 	"uuid":jsonrpc.AjaxJson.uuid,
				 	"fcode":jsonrpc.AjaxJson.fcode,
				 	"params":[RSUtil.encode(_gridSQL)],
				 	"options":_sqlParam
				 };	
				var _querydata=JSON.stringify(_postdata);
				console.log('_postdata='+_postdata);
				_querydata=encodeURIComponent(_querydata);
				//console.log('xxx_postdata='+_postdata);
				if (callback && typeof callback == "function") {
					$grid.jqGrid('setGridParam', {datatype: 'json',url: RestInfo.base_url+'?postData='+_querydata,async: true,loadComplete: callback}).trigger('reloadGrid');
				}
				else {
					$grid.jqGrid('setGridParam', {datatype: 'json',url: RestInfo.base_url+'?postData='+_querydata}).trigger('reloadGrid');
				}
			}
			else {		
				//loadonce=true
				if (callback && typeof callback == "function") {
					jsonrpc.AjaxJson.ajaxExecuteQueryO(_gridSQL, _sqlParam,function(data) {
						var griddata = $.parseJSON(data);
						$grid.setGridParam( { 
				            datatype: 'local',
				            data:griddata
				        }).trigger('reloadGrid'); 
						callback();
					});
				}
				else {
					var griddata = $.parseJSON(jsonrpc.AjaxJson.ajaxExecuteQueryO(_gridSQL, _sqlParam));
					$grid.setGridParam( { 
			            datatype: 'local',
			            data:griddata
			        }).trigger('reloadGrid');
				}
				
			}
		},
setGridParam: function (gridId,paramObject) {
			// show loading message
			$("#"+gridId).jqGrid('setGridParam',paramObject);
			if (paramObject.rowList && paramObject.rowList.length>0) {
				$selbox = $("#gbox_"+gridId+ " .ui-pg-selbox");
				$selbox.empty();
				$.each(paramObject.rowList,function(i,v) {
					$selbox.append($('<option />', {value:v,text:v}));
				});
			}
			if (paramObject.rowNum) {
				$("#gbox_"+gridId+ " .ui-pg-selbox").val(paramObject.rowNum);			
			}
		},
base64toBlob: function (b64Data, contentType, sliceSize) {
	        // function taken from http://stackoverflow.com/a/16245768/2591950
	        // author Jeremy Banks http://stackoverflow.com/users/1114/jeremy-banks
	        contentType = contentType || '';
	        sliceSize = sliceSize || 512;

	        var byteCharacters = window.atob(b64Data);
	        var byteArrays = [];

	        var offset;
	        for (offset = 0; offset < byteCharacters.length; offset += sliceSize) {
	            var slice = byteCharacters.slice(offset, offset + sliceSize);

	            var byteNumbers = new Array(slice.length);
	            var i;
	            for (i = 0; i < slice.length; i = i + 1) {
	                byteNumbers[i] = slice.charCodeAt(i);
	            }

	            var byteArray = new window.Uint8Array(byteNumbers);

	            byteArrays.push(byteArray);
	        }

	        var blob = new window.Blob(byteArrays, {
	            type: contentType
	        });
	        return blob;
	    },
createDownloadLink: function (anchor, base64data, exporttype, filename) {
		var _self=this;
	        var blob;
	        if (window.navigator.msSaveBlob) {
	        	console.log('window.navigator.msSaveBlob');
	            blob = _self.base64toBlob(base64data, exporttype);
	            window.navigator.msSaveBlob(blob, filename);
	            return false;
	        } else if(window.URL.createObjectURL) {
	        	console.log('window.navigator.msSaveBlob');
	            blob = _self.base64toBlob(base64data, exporttype);
	            var blobUrl = window.URL.createObjectURL(blob, exporttype, filename);
	            anchor.href = blobUrl;
	        } else {
	        	console.log('others');
	            var hrefvalue = "data:" + exporttype + ";base64," + base64data;
	            anchor.download = filename;
	            anchor.href = hrefvalue;
	        }

	        // Return true to allow the link to work
	        return true;
	    },
exportExcel: function (gridId,_client) {
			var _self=this;
			//var columnNms = $("#"+gridId).jqGrid('getGridParam','colNames');
			var _colModel=$("#"+gridId).jqGrid ('getGridParam', 'colModel');
		    var theads = "";
		    //console.log('_colModel='+JSON.stringify(_colModel));
		    var colNames=new Array();
		    var ii=0;
		    for(var cc=0;cc<_colModel.length;cc++){
		    	if(!_colModel[cc].hidden && _colModel[cc].label) {
		    		theads = theads +"<th>"+_colModel[cc].label+"</th>";
		    		//colNames[ii++]=_colModel[cc];
		    		var col=new Object();
		    		col.name=_colModel[cc].name;
		    		var _wd="100";
		    		var _ta="left";
		    		if (_colModel[cc].width != null) {
		    			_wd=_colModel[cc].width;
		            }
		    		if (_colModel[cc].align != null) {
		    			_ta=_colModel[cc].align;
		            }
		    		//text-align:center;
		    		col.style=" style='width: " + _wd + ";text-align: "+_ta+"'";
		    		col.name=_colModel[cc].name.toUpperCase();
		    		colNames[ii++]=col;
		    	}
		    	else {
		    		console.log("_colModel[cc].hidden="+_colModel[cc].hidden +" _colModel[cc].label="+_colModel[cc].label);
		    	}
		    }
		    theads = "<tr>"+theads+"</tr>";
		    
		    var html="<table border='1' class='tableList_1 t_space' cellspacing='10' cellpadding='0'>"+theads;
		    var mya=new Array();
		    mya=$("#"+gridId).getDataIDs();  // Get All IDs
		    if(_client) {
		    	/*
		    	var data=$("#"+gridId).getRowData(mya[0]);     // Get First row to get the labels
		        for(i=0;i<mya.length;i++)
		        {
		            html=html+"<tr>";
		            data=$("#"+gridId).getRowData(mya[i]); // get each row
		            for(j=0;j<colNames.length;j++){
		            	html=html+"<td "+colNames[j].style+">"+data[colNames[j].name]+"</td>";
		            }
		            html=html+"</tr>";  // output each row with end of line
		        }
		        */
		    	//mya= $("#"+gridId).jqGrid('getGridParam', 'data');
		    	mya= $("#"+gridId).jqGrid('getRowData');
		    	console.log('mya='+JSON.stringify(mya));
		    	for(i=0;i<mya.length;i++)
		        {
		            html=html+"<tr>";
		            data=mya[i]; // get each row
		            for(j=0;j<colNames.length;j++){
		            	html=html+"<td "+colNames[j].style+">"+data[colNames[j].name]+"</td>";
		            }
		            html=html+"</tr>";  // output each row with end of line
		        }
		    }
		    else {
		    	//var data=
		    	var myUrl = $("#"+gridId).jqGrid('getGridParam', 'url');
		    	var rt=$.ajax({
		    	    url : myUrl,
		    	    type: "GET",
		    	    data : "rows=full",
		    	    contentType: "text/plain; charset=utf-8",
		    	    async: false
		    	}).responseText;
		    	console.log("exportExcel.rt="+rt);
		    	var _rtObj=JSON.parse(rt);
		    	mya=_rtObj.rows;
		    	//console.log("mya.length="+mya.length);
		    	console.log('colNames='+JSON.stringify(colNames));
		    	for(i=0;i<mya.length;i++)
		        {
		            html=html+"<tr>";
		            data=mya[i]; // get each row
		            for(j=0;j<colNames.length;j++){
		            	var colData=data[colNames[j].name];
		            	if(colData==undefined|| colData==null || colData=="null") {
		            		colData="";
		            	}
		            	html=html+"<td "+colNames[j].style+">"+colData+"</td>";
		            }
		            html=html+"</tr>";  // output each row with end of line
		        }
		    }
		    
		    
		    html=html+"</table>";  // end of line at the end
		    //console.log('html='+html);
		    var excelFile = "<html xmlns:o='urn:schemas-microsoft-com:office:office' xmlns:x='urn:schemas-microsoft-com:office:excel' xmlns='http://www.w3.org/TR/REC-html40'>";
		    excelFile += "<head>";
		    excelFile += '<meta http-equiv="Content-type" content="text/html;charset=utf-8" />';
		    excelFile += "<!--[if gte mso 9]>";
		    excelFile += "<xml>";
		    excelFile += "<x:ExcelWorkbook>";
		    excelFile += "<x:ExcelWorksheets>";
		    excelFile += "<x:ExcelWorksheet>";
		    excelFile += "<x:Name>";
		    excelFile += "Sheet1";
		    excelFile += "</x:Name>";
		    excelFile += "<x:WorksheetOptions>";
		    excelFile += "<x:DisplayGridlines/>";
		    excelFile += "</x:WorksheetOptions>";
		    excelFile += "</x:ExcelWorksheet>";
		    excelFile += "</x:ExcelWorksheets>";
		    excelFile += "</x:ExcelWorkbook>";
		    excelFile += "</xml>";
		    excelFile += "<![endif]-->";
		    excelFile += "</head>";
		    excelFile += "<body>";
		    excelFile += html.replace(/"/g, '\'');
		    excelFile += "</body>";
		    excelFile += "</html>";

		    var uri = "data:application/vnd.ms-excel;base64,";
		    //var ctx = { worksheet: $settings.worksheetName, table: htmltable };
			//base64
			var base64_excelFile=window.btoa(unescape(encodeURIComponent(excelFile)));
		    var _excelData= (uri + base64_excelFile);
		    //window.open(_excelData);
		    var anchor = document.createElement('a');
		    _self.createDownloadLink(anchor, base64_excelFile,'application/vnd.ms-excel', 'excelDownload.xls');
		    //anchor.href = _excelData;
	        //setting the file name
		    //anchor.download = 'excelDownload.xls';
	        //triggering the function
		    anchor.click();
	        //just in case, prevent default behaviour
	        //e.preventDefault();
		    
		}
};
var BTUtil={
		loadGrid: function (_ctlId,_cols,_gridSQL,_sqlParam,_btOpt){
			//var _gridSQL='INT007_004';
			//var _sqlParam=[{"name":"[0]","value":"10"}];
			
			
			var _postdata= {
				 	"func":"ajaxExecuteQueryPaging","fcode":jsonrpc.AjaxJson.fcode,
				 	"uuid":jsonrpc.AjaxJson.uuid,
				 	"fcode":jsonrpc.AjaxJson.fcode,
				 	"params":[RSUtil.encode(_gridSQL)],
				 	"options":_sqlParam
				 };	
				var _querydata=JSON.stringify(_postdata);
				//console.log('_postdata='+_postdata);
				//_querydata=encodeURIComponent(_querydata);
				_querydata=CommonUtil.toHex(_querydata);
				//console.log('_postdata='+_postdata);
			var bt_opt={
			    	escape:false,
					columns : _cols,
					url: ctx+'/RestService',//?postData='+_querydata,
		            pageSize: 10,
		            pageList: [10, 50, 100],
		            queryParams: function(p) {
		        		var rt={
		        				postData:_querydata,
		        				type: "json",
		        	            searchTerm: p.search,
		        	            sidx: p.sort,
		        	            sord: p.order,
		        	            rows: p.limit,
		        	            page: (p.offset / p.limit)+1
		        	        };
		        		//console.log('queryParams.p='+JSON.stringify(p));
		        		//console.log('get_query_params rt='+JSON.stringify(rt));
		        		return rt;
		            },
		            pagination: true,
		            sidePagination: 'server',
		            clickToSelect: true,
		            stickyHeader: true,
		            fixedColumns: true,
		      		fixedNumber: 1,
		      		height:400,
		      		checkboxHeader:true,
		            stickyHeaderOffsetLeft: '3em',
		            stickyHeaderOffsetRight: '3em',
		            
		            //singleSelect: true
					//data: jsonDataSearch
				};
			if(_btOpt) {
				$.extend(bt_opt,_btOpt);
			}
			$('#'+_ctlId).bootstrapTable('destroy').bootstrapTable(bt_opt)
			.on('click-row.bs.table', function (e, row, $element, index) {
			});
		},
	buildHeader: function (hdrInfo,_opt) {
		console.log('-----buildHeader=checkbox');
			//http://stackoverflow.com/questions/5385239/jqgrid-how-to-lose-focus-when-i-click-outside-the-grid-or-anywhere-else-for-th/21906387#21906387	
		var ATTRIB_LABEL=0;
		var ATTRIB_NAME=1;
		var ATTRIB_WIDTH=2;
		var ATTRIB_FORMAT=3;
		var ATTRIB_HIDDEN=4;
		var ATTRIB_ALIGN=5;	
		var regExp =/^([chk|sel]+)(\{[^}]*\})$/;
		//label,name,width,format,hidden,align
		//hidden:ns=search,e=edit,chk{"value":"Có:Không"},sel{"value":"1:FedEx|2:InTime|3:TNT|4:ARAMEX"}
		//hidden:fmt{"value":"fncName"}
		//hdrInfo="ICD,icd,100,0,f,l;Mô tả bệnh lý,mo_ta_benh_ly,400,0,f,l";
		//hdrInfo="ICD,Mô tả bệnh lý;100,400;0,0;t,f,l,l";
		//console.log('buildHeader='+hdrInfo);
		var arHdrRow= hdrInfo.split("!");
		var _model=[];
		for(var i1=0;i1<arHdrRow.length;i1++) {
			var arHdr = arHdrRow[i1].split(";");
			var _hdr1R=[];
			
			for(var j = 0;j<arHdr.length;j++) {
				//console.log('arHdr['+j+']='+arHdr[j]);
				var colAttr=arHdr[j].split(",");
				var colInfo=new Object();
				colInfo.title=colAttr[ATTRIB_LABEL];
				if(colAttr[ATTRIB_NAME]) colInfo.field=colAttr[ATTRIB_NAME];
				var width_span=colAttr[ATTRIB_WIDTH];
				var wp_ar=width_span.split(":");
				colInfo.width=wp_ar[0];	
				if(wp_ar.length==3) {
					colInfo.colspan=parseInt(wp_ar[1]);	
					colInfo.rowspan=parseInt(wp_ar[2]);	
				}
				if(colAttr[ATTRIB_FORMAT]!="0") {
					//console.log('arHdr['+j+'] colAttr[ATTRIB_FORMAT]='+colAttr[ATTRIB_FORMAT]);
					//console.log('buildHeader _opt.formatter='+_opt.formatter[colAttr[ATTRIB_FORMAT]].toString());
					colInfo.formatter=_opt.formatter[colAttr[ATTRIB_FORMAT]];
					if(_opt.event)
						colInfo.events = _opt.event;//_opt.event[colAttr[ATTRIB_FORMAT]];//actionEvents;
				}
				
				colInfo.visible=true;
				if(colAttr[ATTRIB_HIDDEN]=="ns") {
					colInfo.searchable=false;
				}
				if(colAttr[ATTRIB_HIDDEN]=="ck") {
					console.log('-----ATTRIB_HIDDEN=checkbox');
					colInfo.checkbox=true;
				}
				else if(colAttr[ATTRIB_HIDDEN]=="e") {
					colInfo.editable=true;
					colInfo.edittype='text';
					_cellEdit=true;
				}
				else if (regExp.test(colAttr[ATTRIB_HIDDEN])) {
					//var regExp =/^([chk|sel]+)(\{[^}]*\})$/;
					//console.log('ATTRIB_HIDDEN '+colAttr[ATTRIB_HIDDEN]);
					//REPORT_ID,REPORT_ID,0,0,t,l;INDICATOR_ID,INDICATOR_ID,0,0,t,l;FORM_ID,FORM_ID,0,0,t,l;EDIT_MODE,EDIT_MODE,0,0,t,l;IS_GROUP,IS_GROUP,0,0,t,l;PARENT_NAME,PARENT_NAME,150,0,t,l;Mã chỉ tiêu,INDICATOR_CODE,50,0,f,l;Tên chỉ tiêu,INDICATOR_NAME,150,0,f,l;Đơn vị tính,INDICATOR_UNIT,50,0,f,l;Tổng số,VAL_1,50,0,sel{"value":"1:FedEx|2:InTime|3:TNT|4:ARAMEX"},l;Nội trú,VAL_2,50,0,e,l
					
					var matches = colAttr[ATTRIB_HIDDEN].match(regExp);
					console.log('matches[2] '+matches[2].split("\|").join(";"));
					//chk{"value":"Có:Không"}
					//sel{value:"1:FedEx;2:InTime;3:TNT;4:ARAMEX"}
					if(matches[1]=='chk') {
						colInfo.editable=true;
						colInfo.edittype='checkbox';
						colInfo.editoptions=JSON.parse(matches[2].split("\|").join(";"));
					} else if(matches[1]=='sel') {
						//sel{"value":"1:FedEx|2:InTime|3:TNT|4:ARAMEX"}
						colInfo.editable=true;
						var sel_opt=JSON.parse(matches[2].split("\|").join(";"));
						colInfo.editable={type: 'select',source: [{value: 0, text: "Mới đăng ký"},{value: 1, text: "Đang hoạt động"}, {value: 2, text: "Dừng hoạt động"}]};
						colInfo.editoptions=JSON.parse(matches[2].split("\|").join(";"));
					}
					else {
						//hidden:fmt{"value":"fncName"}
						var fmt_opt=JSON.parse(matches[2]);
						colInfo.formatter=_opt.formatter[fmt_opt.value];
					}
					_cellEdit=true;
					//editable: true,edittype:"select",editoptions:{value:"FE:FedEx;IN:InTime;TN:TNT;AR:ARAMEX"}},
				}
				else if(colAttr[ATTRIB_HIDDEN]=="t") {
					colInfo.visible=false;
				}
				
				if(colAttr[ATTRIB_ALIGN]=="l") {
					colInfo.align="left";
				}
				else if(colAttr[ATTRIB_ALIGN]=="r") {
					colInfo.align="right";
				}
				else if(colAttr[ATTRIB_ALIGN]=="c") {
					colInfo.align="center";
				}
				
				var ruleRegex=/^([aed|]+)$/;
				_hdr1R.push(colInfo);
			}
			//_model.push(_hdr1R);
			_model[i1]=_hdr1R;
		}
		return _model[0];
	}
};
//--------- TreeMgr ----------------------------------------------------------------------------------------
TreeMgr=function(ctlId,_opt,parent, openFirstNode = true) {
	var _self=this;
	this._parent = parent;
	this.openFirstNode = openFirstNode;
	var onClick;
	this._opts={
		"parent_icon": "nc-icon-outline business_bank",
		"child_icon": "nc-icon-outline business_bank",
		"parent": [{ "icon": "-ap li-icon icon-plus", "action": "child-add", "title": "Thêm mới" }],
		"child": [
			{ "icon": "-ap li-icon icon-plus", "action": "child-add", "title": "Thêm mới" }
			,{ "icon": "-ap li-icon icon-trash", "action": "item-delete", "title": "Xóa" }]
		,"fields":{"id":"org_id","parentid":"parent_id","text":"org_name","icon":"icon"}
		,
		_type:'tree',
		_selAll:false,
		_maxLevel:2,
		sqlTree:'ADM001_001',
		sqlSearch:'ADM001_002',
		pathField:'ORG_PATH',
		extraFields:'acttype,icon',//ORG_ID||'#'||PARENT_ID||'#'||ORG_NAME||'#'||level||'#'||CONNECT_BY_ISLEAF
		//sqlChild:'ORG022',
		par:[]
	};
	//console.log('_opt='+JSON.stringify(_opt));
	this.setOption(_opt);
	this._cltId=ctlId;
	console.log("----------Không có dữ liệu  ----------------")
	this._build=function (menu_ar,_parentId,_maxLevel,_startLevel,_level) {
		var _opts=_self._opts;
		var leafFld='isleaf';
		var _html = '';
		var _type=_opts._type;
		var selAll=_opts.selAll;
		//var _maxLevel=_opts._maxLevel;
		//console.log('_maxLevel='+_maxLevel+' _startLevel='+_startLevel+' _level='+_level);
		if(_maxLevel>0 && _maxLevel<_level) 
			return _html;
		var ul_class="tree-list-cus";
		//console.log('_opts='+JSON.stringify(_opts));
		var opt=[];
		var actType=0;
		if(_opts.action.length>0) {
			if(_level<_opts.action.length) {
				actType=_level;//opt=_opts.action[_level];
			}
			else {
				actType=_opts.action.length-1;//opt=_opts.action[_opts.action.length-1];
			}
		}
		if(_level>0) {
			ul_class="menu-child";
		}
		else {
			//console.log('menu_ar='+JSON.stringify(menu_ar));
		}
		var _checkAll='';
		var idFld="id",textFld="text";
		var iconFld;
		var _icon=_opts.parent_icon;
		if(_opts.fields) {
			idFld=_opts.fields.id;
			textFld=_opts.fields.text;
			console.log("textFld:"+textFld);
			if(_opts.fields.icon) {
				iconFld=_opts.fields.icon
			}
			else {
				if(_startLevel+_level>0) {
					_icon=_opts.child_icon;
				}
			}
		}
		if(_opts._type=="checkbox") {
			ul_class+=" no-icon";
			if(_opts._selAll) _checkAll='checked';
		}
		else if(_type=="list") {
			ul_class+=" no-child";
			
		} else {
			if(_opts._type=="radio") {
				ul_class+=" no-icon";
			}
		}
		
		_html += '<ul class="'+ul_class+'">';
		var openFirst= this.openFirstNode == true ? 'opened' : '';
		for (var i1 = 0; i1 < menu_ar.length; i1++) {
			var item = menu_ar[i1];
			var _act=item.acttype;
			if(_act!=undefined) {
				actType=_act;
			}
			opt=_opts.action[actType];
			var _id=item[idFld],_text=FormUtil.unescape(item[textFld]);
			if(iconFld) {
				_icon=item[iconFld];
			}
			
			if(_type == 'checkbox') {
				_html += '<li class="no-icon">';
				_html += '<div class="item">';
				_html += '<span class="down -ap icon-chevron-thin-down"></span>';
				_html += '<div class="check-action">';
				_html += '<input type="checkbox" class="check" id="'+_id+'" action="item-click" data="'+_id+'" '+_checkAll+'>';
				_html += '<span class="name">'+DOMPurify.sanitize(_text)+'</span>';
				_html += '</div>';
				_html += '</div>';
			}
			else {
				if(_type == 'radio') {
					_html += '<li class="no-icon">';
					_html += '<div class="item">';
					_html += '<span class="down -ap icon-chevron-thin-down"></span>';
					_html += '<div class="check-action">';
					_html += '<input type="radio" class="check" id="'+_id+'" action="item-click" data="'+_id+'" '+_checkAll+'>';
					_html += '<span class="name">'+DOMPurify.sanitize(_text)+'</span>';
					_html += '</div>';
					_html += '</div>';
				}
				else {
					//<div class="options dropdown"><span class="icon -ap  icon-dots-three-vertical" data-toggle="dropdown"></span>
					//<ul class="dropdown-menu"><li><a href="#" onclick="DS.treeObj_clickDel(1)"><span class="-ap li-icon icon-trash"></span> Xóa</a></li>
					//</ul></div>
				
					var _more=0;
					if(_maxLevel==_level+1 && item[leafFld]!=undefined) {
						_more=1-item[leafFld];
					}
					_html += '<li class="'+openFirst+'">';
					if(openFirst) openFirst='';
					_html += '<a action="item-select" data="'+_id+'" parent="'+_parentId+'" more="'+_more+'" lvl="'+(_startLevel+_level)+'">'+DOMPurify.sanitize(FormUtil.unescape(_text));
					if((item.hasOwnProperty('is_icon') &&  item.is_icon==1)|| !item.hasOwnProperty('is_icon')){
						_html += '<span class="down -ap icon-chevron-thin-down"></span>';
					}
					_html += '<span class="icon nc-icon-outline '+_icon+'"></span>';
					_html += '</a>';
					_html += '<div class="options dropdown">';
					if((item.hasOwnProperty('is_icon') &&  item.is_icon==1)|| !item.hasOwnProperty('is_icon')){
						if(opt && opt.length>0){
							_html += '<span class="icon -ap  icon-dots-three-vertical" data-toggle="dropdown" aria-expanded="true"></span>';
						}
						_html += '<ul class="dropdown-menu">';
						if(opt && opt.length>0){
							for(var i2=0;i2<opt.length;i2++) {
								_html += '    <li><a action="'+opt[i2].action+'" data="'+_id+'" parent="'+_parentId+'"><span class="'+opt[i2].icon+'"></span> '+opt[i2].title+'</a></li>';
							}
						}
					}else{
				
						_html += '<ul class="dropdown-menu">';
						
					}
					_html += '</ul>';
					_html += '</div>';
				}				
			}
			if (item.children != undefined && item.children.length > 0) {
				_html += this._build(item.children,_id,_maxLevel,_startLevel,_level+1);
			}
			_html += '</li>';
		}
		if(menu_ar.length ==0){
			_html += '<li>Không có kết quả </li>';
		}
		_html += '</ul>';
		//console.log('ctlId='+ctlId+' _html='+_html);
		
		return _html;
	}

	this._buildHVTC=function (menu_ar,_parentId,_maxLevel,_startLevel,_level) {
		var _opts=_self._opts;
		var leafFld='isleaf';
		var _html = '';
		var _type=_opts._type;
		var selAll=_opts.selAll;
		//var _maxLevel=_opts._maxLevel;
		//console.log('_maxLevel='+_maxLevel+' _startLevel='+_startLevel+' _level='+_level);
		if(_maxLevel>0 && _maxLevel<_level)
			return _html;
		var ul_class="tree-list-cus";
		//console.log('_opts='+JSON.stringify(_opts));
		var opt=[];
		var actType=0;
		if(_opts.action.length>0) {
			if(_level<_opts.action.length) {
				actType=_level;//opt=_opts.action[_level];
			}
			else {
				actType=_opts.action.length-1;//opt=_opts.action[_opts.action.length-1];
			}
		}
		if(_level>0) {
			ul_class="menu-child";
		}
		else {
			//console.log('menu_ar='+JSON.stringify(menu_ar));
		}
		var _checkAll='';
		var idFld="id",textFld="text";
		var iconFld;
		var _icon=_opts.parent_icon;
		if(_opts.fields) {
			idFld=_opts.fields.id;
			textFld=_opts.fields.text;
			console.log("textFld:"+textFld);
			if(_opts.fields.icon) {
				iconFld=_opts.fields.icon
			}
			else {
				if(_startLevel+_level>0) {
					_icon=_opts.child_icon;
				}
			}
		}
		if(_opts._type=="checkbox") {
			ul_class+=" no-icon";
			if(_opts._selAll) _checkAll='checked';
		}
		else if(_type=="list") {
			ul_class+=" no-child";

		} else {
			if(_opts._type=="radio") {
				ul_class+=" no-icon";
			}
		}

		_html += '<ul class="'+ul_class+'">';
		var openFirst='opened';
		for (var i1 = 0; i1 < menu_ar.length; i1++) {
			var item = menu_ar[i1];
			var _act=item.acttype;
			if(_act!=undefined) {
				actType=_act;
			}
			opt=_opts.action[actType];
			var _id=item[idFld],_text=FormUtil.unescape(item[textFld]);
			if(iconFld) {
				_icon=item[iconFld];
			}

			if(_type == 'checkbox') {
				_html += '<li class="no-icon">';
				_html += '<div class="item">';
				_html += '<span class="down -ap icon-chevron-thin-down"></span>';
				_html += '<div class="check-action">';
				_html += '<input type="checkbox" class="check" id="'+_id+'" action="item-click" data="'+_id+'" '+_checkAll+'>';
				_html += '<span class="name">'+DOMPurify.sanitize(_text)+'</span>';
				_html += '</div>';
				_html += '</div>';
			}
			else {
				if(_type == 'radio') {
					_html += '<li class="no-icon">';
					_html += '<div class="item">';
					_html += '<span class="down -ap icon-chevron-thin-down"></span>';
					_html += '<div class="check-action">';
					_html += '<input type="radio" class="check" id="'+_id+'" action="item-click" data="'+_id+'" '+_checkAll+'>';
					_html += '<span class="name">'+DOMPurify.sanitize(_text)+'</span>';
					_html += '</div>';
					_html += '</div>';
				}
				else {
					//<div class="options dropdown"><span class="icon -ap  icon-dots-three-vertical" data-toggle="dropdown"></span>
					//<ul class="dropdown-menu"><li><a href="#" onclick="DS.treeObj_clickDel(1)"><span class="-ap li-icon icon-trash"></span> Xóa</a></li>
					//</ul></div>

					var _more=0;
					if(_maxLevel==_level+1 && item[leafFld]!=undefined) {
						_more=1-item[leafFld];
					}
					_html += '<li class="'+openFirst+'">';
					if(openFirst) openFirst='';
					_html += '<a action="item-select" data="'+_id+'" parent="'+_parentId+'" more="'+_more+'" lvl="'+(_startLevel+_level)+'">'+DOMPurify.sanitize(FormUtil.unescape(_text));
					if((item.hasOwnProperty('is_icon') &&  item.is_icon==1)|| !item.hasOwnProperty('is_icon')){
						_html += '<span class="down -ap icon-chevron-thin-down"></span>';
					}
					if(item.hasOwnProperty('is_group') && item.is_group!=1){
						_html += '<br><span style="color: #8c8c8c; font-weight: normal; font-size: 11px">'+ "V" + item['version_hvtc']+'</span>';
						switch (item['status_hvtc']) {
							case 0:
								//soạn thảo
								_html += '<br><span style="background: rgba(186,186,186,0.15); color: #4A4A4A; font-size: 11px; padding: 5px; border-radius: 5px">'+ item['status_hvtc_name']+'</span>';
								break;
							case 1:
								//Gửi duyệt
								_html += '<br><span style="background: rgba(255, 140, 0, 0.15); color: #FF8C00; font-size: 11px; padding: 5px; border-radius: 5px">'+ item['status_hvtc_name']+'</span>';
								break;
							case 2:
								//từ chối duyệt
								_html += '<br><span style="background: rgba(198, 37, 57, 0.15); color: #C62539; font-size: 11px; padding: 5px; border-radius: 5px">'+ item['status_hvtc_name']+'</span>';
								break;
							case 3:
								//phê duyệt
								_html += '<br><span style="background: rgba(11, 152, 213, 0.15); color: #0B98D5; font-size: 11px; padding: 5px; border-radius: 5px">'+ item['status_hvtc_name']+'</span>';
								break;
							case 4:
								//từ chối xuất bản
								_html += '<br><span style="background: rgba(198, 37, 57, 0.15); color: #C62539; font-size: 11px; padding: 5px; border-radius: 5px">'+ item['status_hvtc_name']+'</span>';
								break;
							case 5:
								//xuấn bản
								_html += '<br><span style="background: rgba(78, 165, 72, 0.15); color: #4EA548; font-size: 11px; padding: 5px; border-radius: 5px">'+ item['status_hvtc_name']+'</span>';
								break;
						}
					}
					_html += '<span class="icon nc-icon-outline '+_icon+'"></span>';
					_html += '</a>';
					_html += '<div class="options dropdown">';
					if((item.hasOwnProperty('is_icon') &&  item.is_icon==1)|| !item.hasOwnProperty('is_icon')){
						if(opt && opt.length>0){
							_html += '<span class="icon -ap  icon-dots-three-vertical" data-toggle="dropdown" aria-expanded="true"></span>';
						}
						_html += '<ul class="dropdown-menu">';
						if(opt && opt.length>0){
							for(var i2=0;i2<opt.length;i2++) {
								_html += '    <li><a action="'+opt[i2].action+'" data="'+_id+'" parent="'+_parentId+'"><span class="'+opt[i2].icon+'"></span> '+opt[i2].title+'</a></li>';
							}
						}
					}else{

						_html += '<ul class="dropdown-menu">';

					}
					_html += '</ul>';
					_html += '</div>';
				}
			}
			if (item.children != undefined && item.children.length > 0) {
				_html += this._buildHVTC(item.children,_id,_maxLevel,_startLevel,_level+1);
			}
			_html += '</li>';
		}
		if(menu_ar.length ==0){
			_html += '<li>Không có kết quả </li>';
		}
		_html += '</ul>';
		//console.log('ctlId='+ctlId+' _html='+_html);

		return _html;
	}
}
TreeMgr.prototype.setOption=function(_opt) {
	if(_opt) $.extend(this._opts,_opt);
	if(!this._opts.action && this._opts.parent) {
		this._opts.action=[];
		this._opts.action[0]=this._opts.parent;
		this._opts.action[1]=this._opts.child;
	}
}
TreeMgr.prototype.build=function (menu_ar) {
	var _self=this;
	var _html = '';
	_html=_self._build(menu_ar,0,0);
	$('#'+_self._cltId).html(_html);
	_self.bindEvent();
}
TreeMgr.prototype.load=function(_search,_startWith,_startLevel,_leaf) {
	var _self=this;
	var _html = '';
	var _opts=_self._opts;
	var _maxLevel=_opts._maxLevel;
	//_sql_par = RSUtil.buildParam("", [_tenant_id,_tenant_id,_group_id]);
	_sql_par = FormUtil.copyArray(_opts.par);
	var _par1 =[];
	
	var _sql=_opts.sqlTree;
	var _maxLevel=0+_opts._maxLevel;
	if(_search) {
		_par1=RSUtil.buildParam("", [_search,_startWith]);
		_sql=_opts.sqlSearch;
		_maxLevel=0;
	}
	else {
		var _ml=_maxLevel;
		if(_ml==0) _ml=10000;
		_par1=RSUtil.buildParam("", [_ml,_startWith]);
		if(_startLevel>0) {
			_sql=_opts.sqlChild;
			if(!_sql) _sql=_opts.sqlTree;
		}
	}
	Array.prototype.push.apply(_sql_par, _par1);
	var dataTree = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_sql,_sql_par));
	//console.log('dataTree='+JSON.stringify(dataTree));
	var menu_ar=[];
	if(_search) {
		menu_ar=TreeUtil._buildTree(_opts.fields,dataTree,'|','#',_opts.pathField,_opts.extraFields);
	}
	else {
		menu_ar=TreeUtil._makeTree(_opts.fields, dataTree);
	}
	console.log('menu_ar='+JSON.stringify(menu_ar));
	console.log('_startLevel='+_startLevel);
	if(_leaf==undefined||_leaf==0) {
		//this._build=function (menu_ar,_parentId,_maxLevel,_level, _opts,_type,selAll) {
		_html=this._build(menu_ar,0,_maxLevel,_startLevel,0);
		//console.log('_self._cltId='+_self._cltId+' _html='+_html);
		$('#'+_self._cltId).html(_html);
	}
	else {
		//$('#'+ctrlId).find('a[data='+_startWith+']').html(_html);
		console.log('_startWith='+_startWith);
		$('#'+_self._cltId).find('a[action=item-select][data='+_startWith+']').each(function(){
			console.log('found _startWith='+_startWith);
			_html=_self._build(menu_ar,_startWith,_maxLevel,_startLevel,0);
			var $parent=$(this).parent();
			$(this).attr("xxx",_startWith);
			$(this).attr("more",0);
			var tmp=$parent.html();
			console.log('found tmp='+tmp);
			console.log('found _html='+_html);
			
			$parent.html(tmp+_html);
			if($parent.hasClass("opened")){
	        	$parent.removeClass("opened");
	        }else{
	        	$parent.addClass("opened");
	        }
			$(".do-nicescroll").getNiceScroll().resize();
		});
	}
	_self.bindEvent();
	if(_self._opts.onLoad) {
		_self._opts.onLoad();
	}
}

TreeMgr.prototype.loadTreeHVTC=function(_search,_startWith,_startLevel,_leaf) {
	var _self=this;
	var _html = '';
	var _opts=_self._opts;
	var _maxLevel=_opts._maxLevel;
	//_sql_par = RSUtil.buildParam("", [_tenant_id,_tenant_id,_group_id]);
	_sql_par = FormUtil.copyArray(_opts.par);
	var _par1 =[];

	var _sql=_opts.sqlTree;
	var _maxLevel=0+_opts._maxLevel;
	if(_search) {
		_par1=RSUtil.buildParam("", [_search,_startWith]);
		_sql=_opts.sqlSearch;
		_maxLevel=0;
	}
	else {
		var _ml=_maxLevel;
		if(_ml==0) _ml=10000;
		_par1=RSUtil.buildParam("", [_ml,_startWith]);
		if(_startLevel>0) {
			_sql=_opts.sqlChild;
			if(!_sql) _sql=_opts.sqlTree;
		}
	}
	Array.prototype.push.apply(_sql_par, _par1);
	var dataTree = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_sql,_sql_par));
	//console.log('dataTree='+JSON.stringify(dataTree));
	var menu_ar=[];
	if(_search) {
		menu_ar=TreeUtil._buildTree(_opts.fields,dataTree,'|','#',_opts.pathField,_opts.extraFields);
	}
	else {
		menu_ar=TreeUtil._makeTree(_opts.fields, dataTree);
	}
	console.log('menu_ar='+JSON.stringify(menu_ar));
	console.log('_startLevel='+_startLevel);
	if(_leaf==undefined||_leaf==0) {
		//this._build=function (menu_ar,_parentId,_maxLevel,_level, _opts,_type,selAll) {
		_html=this._buildHVTC(menu_ar,0,_maxLevel,_startLevel,0);
		//console.log('_self._cltId='+_self._cltId+' _html='+_html);
		$('#'+_self._cltId).html(_html);
	}
	else {
		//$('#'+ctrlId).find('a[data='+_startWith+']').html(_html);
		console.log('_startWith='+_startWith);
		$('#'+_self._cltId).find('a[action=item-select][data='+_startWith+']').each(function(){
			console.log('found _startWith='+_startWith);
			_html=_self._buildHVTC(menu_ar,_startWith,_maxLevel,_startLevel,0);
			var $parent=$(this).parent();
			$(this).attr("xxx",_startWith);
			$(this).attr("more",0);
			var tmp=$parent.html();
			console.log('found tmp='+tmp);
			console.log('found _html='+_html);

			$parent.html(tmp+_html);
			if($parent.hasClass("opened")){
				$parent.removeClass("opened");
			}else{
				$parent.addClass("opened");
			}
			$(".do-nicescroll").getNiceScroll().resize();
		});
	}
	_self.bindEvent();
	if(_self._opts.onLoad) {
		_self._opts.onLoad();
	}
}

TreeMgr.prototype.load2=function(_search,_startWith,_startLevel,_leaf) {
	var _self=this;
	var _html = '';
	var _opts=_self._opts;
	var _maxLevel=_opts._maxLevel;
	//_sql_par = RSUtil.buildParam("", [_tenant_id,_tenant_id,_group_id]);
	_sql_par = FormUtil.copyArray(_opts.par);
	var _par1 =[];

	var _sql=_opts.sqlTree;
	var _maxLevel=0+_opts._maxLevel;
	if(_search) {
		_par1=RSUtil.buildParam("", [_startWith, _search]);
		_sql=_opts.sqlSearch;
		_maxLevel=0;
	}
	else {
		var _ml=_maxLevel;
		if(_ml==0) _ml=10000;
		_par1=RSUtil.buildParam("", [_ml,_startWith]);
		if(_startLevel>0) {
			_sql=_opts.sqlChild;
			if(!_sql) _sql=_opts.sqlTree;
		}
	}
	Array.prototype.push.apply(_sql_par, _par1);
	var dataTree = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_sql,_sql_par));
	//console.log('dataTree='+JSON.stringify(dataTree));
	var menu_ar=[];
	if(_search) {
		menu_ar=TreeUtil._buildTree(_opts.fields,dataTree,'$~$','#',_opts.pathField,_opts.extraFields);
	}
	else {
		menu_ar=TreeUtil._makeTree(_opts.fields, dataTree);
	}
	console.log('menu_ar='+JSON.stringify(menu_ar));
	console.log('_startLevel='+_startLevel);
	if(_leaf==undefined||_leaf==0) {
		//this._build=function (menu_ar,_parentId,_maxLevel,_level, _opts,_type,selAll) {
		_html=this._build(menu_ar,0,_maxLevel,_startLevel,0);
		//console.log('_self._cltId='+_self._cltId+' _html='+_html);
		$('#'+_self._cltId).html(_html);
	}
	else {
		//$('#'+ctrlId).find('a[data='+_startWith+']').html(_html);
		console.log('_startWith='+_startWith);
		$('#'+_self._cltId).find('a[action=item-select][data='+_startWith+']').each(function(){
			console.log('found _startWith='+_startWith);
			_html=_self._build(menu_ar,_startWith,_maxLevel,_startLevel,0);
			var $parent=$(this).parent();
			$(this).attr("xxx",_startWith);
			$(this).attr("more",0);
			var tmp=$parent.html();
			console.log('found tmp='+tmp);
			console.log('found _html='+_html);

			$parent.html(tmp+_html);
			if($parent.hasClass("opened")){
				$parent.removeClass("opened");
			}else{
				$parent.addClass("opened");
			}
			$(".do-nicescroll").getNiceScroll().resize();
		});
	}
	_self.bindEvent();
	if(_self._opts.onLoad) {
		_self._opts.onLoad();
	}
}

TreeMgr.prototype.bindEvent=function() {
	var _self=this;
	var ctrlId=_self._cltId;
	
	$("#"+ctrlId+" .tree-list-cus").off();
	$("#"+ctrlId+" .tree-list-cus").on("click","a",function(e){
		console.log('tree click A');
			$parent = $(this).parent();
			$parents = $parent.parents("li");
			$parentsID = $parent.parents(".tree-list-cus");
	        $parentsID.find("li").removeClass("active");
	        $parent.toggleClass("active");
	        if ($parent.find(">ul").length) {
	        }else{
	        	$parent.removeClass("opened");
	        }
		$(".do-nicescroll").getNiceScroll().resize();
		
	});
	if(_self.onClick) _self.onClick();
	$("#"+ctrlId+" .tree-list-cus .down").off();
	$("#"+ctrlId+" .tree-list-cus .down").click(function(e){
		e.stopPropagation();
		console.log('tree click .down');
		var $anchor=$(this).parent();
		var _html=$anchor.html();
		console.log('tree click .down a._html='+_html);
		if($anchor.attr("more") && parseInt($anchor.attr("more"))==1) {
			var _id=$anchor.attr("data");
			var _lvl=$anchor.attr("lvl");
			console.log('has more _id='+_id+' _lvl='+_lvl);
			_self.load('',_id,_lvl,1);
			$anchor.attr("more",0);
			
		}
		else {
			console.log('no more');
			$parent=$(this).parent().parent();
			$parents = $parent.parents("li");
	        $parent.siblings().removeClass("opened");
	        $parents.siblings().removeClass("opened");
	        if($parent.hasClass("opened")){
	        	$parent.removeClass("opened");
	        }else{
	        	$parent.addClass("opened");
	        }
		}
        $(".do-nicescroll").getNiceScroll().resize();
	});
	var total=$("#"+ctrlId+" .tree-list-cus > li").length;
	$("#"+ctrlId+" .tree-list-cus > li").each(function(i){
		if(i > total/2){
			if(i == 2)
				$(this).find(".dropdown-menu").removeClass("reverse");
			else
				$(this).find(".dropdown-menu").addClass("reverse");
		}else{
			$(this).find(".dropdown-menu").removeClass("reverse");
		}
	});
}

//--------- TreeUtil ---------------------------------------------------------------------------------------
function showObj(obj) {
	var output = '';
	for (property in obj) {
		output += property + ': ' + obj[property] + '; ';
	}
	//console.log('showObj: ' + output);
}
var TreeUtil={
		_buildTree :function(options,data,spR,spC,path,extFld) {
			var _id=0,_pid=1,_name=2,_level=3,_isleaf=4;
			var _extFld=extFld.split(',');
			//ORG_ID||'#'||PARENT_ID||'#'||ORG_NAME||'#'||level||'#'||CONNECT_BY_ISLEAF, '|'
			var children, e, id, o, pid, temp, _i, _len, _ref;
			  id = options.id || "id";
			  pid = options.parentid || "parentid";
			  children = options.children || "children";
			  name = options.text || "name";
			  temp = {};
			  o = [];
			  var _check={};
			for(var i1=0;i1<data.length;i1++) {
				//console.log('data['+i1+']='+JSON.stringify(data[i1]));
				var rows=data[i1][path].split(spR);
				for(var i2=1;i2<rows.length;i2++) {
					//console.log('rows['+i1+']['+i2+']='+rows[i2]);
					var cols=rows[i2].split(spC);
					//treeData[cols[id]]={id:cols[id]}
					var itmId=cols[_id];
					if(_check[itmId]!=undefined) {
						continue;
					}
					e={};
					e[id]=cols[_id];
					e[pid]=cols[_pid];
					e[name]=cols[_name];
					e['level']=cols[_level];
					e['isleaf']=cols[_isleaf];
					for(var j=0;j<_extFld.length;j++) {
						e[_extFld[j]]=cols[5+j];
					}
				    e[children] = [];
				    temp[e[id]] = e;
				    if (temp[e[pid]] != null ) {
				    	//console.log('temp[e[pid]]='+ JSON.stringify(temp[e[pid]]));
				    	//console.log('temp[e[pid]].children='+ JSON.stringify(e));
				    	if(_check[e[id]]==undefined) {
				    		_check[e[id]]=e;
				      		temp[e[pid]][children].push(e);
				    	}
				    } else {
				    	//console.log('_check['+e[id]+']='+ JSON.stringify(_check[e[id]]));
				      if(_check[e[id]]==undefined) {
				    	  _check[e[id]]=e;
				    	  o.push(e);
					      //console.log('o.push(e)='+ JSON.stringify(o));
				      }
				      
				    }
				}
			}
			return o;
		},
	_makeTree : function(options,data) {
			  var children, e, id, o, pid, temp, _i, _len, _ref;
			  id = options.id || "id";
			  pid = options.parentid || "parentid";
			  children = options.children || "children";
			  temp = {};
			  o = [];
			  _ref = data;
			 
			  for (_i = 0, _len = _ref.length; _i < _len; _i++) {
			    //e = _ref[_i];
				//_ref[_i].HTML='';
				  //console.log('_makeTree='+ JSON.stringify(_ref[_i]));
				//var s=showObj(_ref[_i]);
				//console.log('_ref['+_i+']='+s);
				e={};
			    for (var _property in _ref[_i]) {
		          if (_ref[_i].hasOwnProperty(_property)) {
		          	e[_property.toLowerCase()]=_ref[_i][_property];
		          }
			    }
			    e[children] = [];
			    temp[e[id]] = e;
			    if (temp[e[pid]] != null) {
			    	//console.log('_makeTree.e['+pid+']='+ JSON.stringify(e[pid]));
			      temp[e[pid]][children].push(e);
			    } else {
			      o.push(e);
			    }
			  }
			  //console.log("reload_newData="+JSON.stringify(o));
			  return o;
			},	
init:function (treeId,_checkbox,_selectMode, _dnd) {
	/*
	 $("#selector").fancytree({
    activeVisible: true, // Make sure, active nodes are visible (expanded).
    aria: false, // Enable WAI-ARIA support.
    autoActivate: true, // Automatically activate a node when it is focused (using keys).
    autoCollapse: false, // Automatically collapse all siblings, when a node is expanded.
    autoScroll: false, // Automatically scroll nodes into visible area.
    clickFolderMode: 4, // 1:activate, 2:expand, 3:activate and expand, 4:activate (dblclick expands)
    checkbox: false, // Show checkboxes.
    debugLevel: 2, // 0:quiet, 1:normal, 2:debug
    disabled: false, // Disable control
    focusOnSelect: false, // Set focus when node is checked by a mouse click
    escapeTitles: false, // Escape `node.title` content for display
    generateIds: false, // Generate id attributes like <span id='fancytree-id-KEY'>
    idPrefix: "ft_", // Used to generate node id´s like <span id='fancytree-id-<key>'>.
    icon: true, // Display node icons.
    keyboard: true, // Support keyboard navigation.
    keyPathSeparator: "/", // Used by node.getKeyPath() and tree.loadKeyPath().
    minExpandLevel: 1, // 1: root node is not collapsible
    quicksearch: false, // Navigate to next node by typing the first letters.
    selectMode: 2, // 1:single, 2:multi, 3:multi-hier
    tabindex: "0", // Whole tree behaves as one single control
    titlesTabbable: false // Node titles can receive keyboard focus
});
	 */
	var t_opt={
		  extensions: ["filter"],
		  checkbox: _checkbox,
	      selectMode: 2,
	      autoScroll: true,
	      debugLevel: 0,
	      folder: true,
	      quicksearch: true,
	      source: [],
	      filter: {
	          autoApply: true,
	          // autoExpand: true,
	          mode: "hide"
	      }
	      
			/*
	      ,select: function(event, data) {
	          nguoidung = $.map(data.tree.getSelectedNodes(), function(node) {
	          	console.log('select='+node.key);
	              return node.key;
	          });
	      }
	      */
	  };
		if(_dnd) {
			t_opt.extensions=["dnd", "edit","filter"];
			t_opt.dnd={
		          autoExpandMS: 400,
		          focusOnClick: true,
		          preventVoidMoves: true, // Prevent dropping nodes 'before self', etc.
		          preventRecursiveMoves: true, // Prevent dropping nodes on own descendants
		          dragStart: _dnd.dragStart,
		          dragEnter: _dnd.dragEnter,
		          dragDrop: _dnd.dragDrop
		        };
			}
		if(_selectMode){
			t_opt.selectMode=_selectMode;
		}
//				console.log('fcTree_init='+treeId);
				$("#"+treeId).fancytree(t_opt);
			  var tree = $("#"+treeId).fancytree("getTree");
			  return tree;
			  
			},
load: function (treeId,_data,_bExpand) {
	var _self=this;
				if(_data!=undefined) {
					/**/
					$(function() {
						var _newData=_self._makeTree({id:"key",parentid:"parent"},_data);
						var tree = $("#"+treeId).fancytree("getTree");
//						console.log("reload_newData="+JSON.stringify(_newData));
						tree.reload(_newData);
						if(_bExpand) {
							$("#"+treeId).fancytree("getRootNode").visit(function(node){
						        node.setExpanded(true);
						    });
						}
					});
					
				}
				else {
					console.log('fcTree_load._data=undefined');
				}
			}
};
//--------- UploadUtil ---------------------------------------------------------------------------------------
var UploadUtil={
	upload:function(_formId,_param,_succFnc) {
		$("#param").value=_param;
		var opts={
	    		url: "../upload/saveFile.jsp",
	    		type: "post",
	    		dataType: "json",
	    		success:function(data)
	    		{
	    			console.log('upload data.id='+data.id);
	    			$('#imgMEDIA_ID').attr("src",data.url);
	    		}
	    };
		if(typeof _succFnc =="function") {
			opts.success=_succFnc;
		}
		
    	$("#"+_formId).ajaxForm(opts).submit();
	},
	uploadBase64:function(_data,_fileType,_succFnc) {
		//var _data='data:audio/wav;base64,UklGRixAKABXQVZFZm10IBAAAAABAAIARKwAABCxAgAEABAAZGF0Y�EJ4AngCR4KHgpYClgKcApwCnwKfAqGCoYKcgpyCkEKQQoSChIK3QndCZcJlwljCWMJWglaCQ==';
		//var rt=jsonrpc.AjaxJson.uploadMediaBase64(_data,'wav');
		if(typeof _succFnc =="function") {
			jsonrpc.AjaxJson.uploadMediaBase64(_data,_fileType,_succFnc);
		}
		else {
			var rt=jsonrpc.AjaxJson.uploadMediaBase64(_data,_fileType);
			
			return {id: rt,url: '../upload/getdata.jsp?id='+rt};
		}
		
	},
	deleteMedia:function(_mediaId,_succFnc) {
		//var _data='data:audio/wav;base64,UklGRixAKABXQVZFZm10IBAAAAABAAIARKwAABCxAgAEABAAZGF0Y�EJ4AngCR4KHgpYClgKcApwCnwKfAqGCoYKcgpyCkEKQQoSChIK3QndCZcJlwljCWMJWglaCQ==';
		//var rt=jsonrpc.AjaxJson.uploadMediaBase64(_data,'wav');
		if(typeof _succFnc =="function") {
			jsonrpc.AjaxJson.deleteMedia(_mediaId,_succFnc);
		}
		else {
			var rt=jsonrpc.AjaxJson.deleteMedia(_mediaId);
			
			return rt;
		}
		
	}
	
};
function htmlEncode ( html )
{
	html = $.trim(html);
	return html.replace(/[&"'\<\>]/g, function(c) 
	{
		  switch (c) 
		  {
			  case "&":
			    return "&amp;";
			  case "'":
			    return "&#39;";
			  case '"':
			    return "&quot;";
			  case "<":
			    return "&lt;";
 			  default:
			    return "&gt;";
		  }
	});
};
/*
WITH flt AS (
	SELECT SYS_CONNECT_BY_PATH(ORG_ID||'#'||PARENT_ID||'#'||FULL_NAME||'#'||level||'#'||CONNECT_BY_ISLEAF, '|') ORG_PATH
	FROM org_organization WHERE FULL_NAME LIKE '%[S]%' START WITH NVL(PARENT_ID,0)=[I]  CONNECT BY PRIOR ORG_ID = PARENT_ID
) 
SELECT REGEXP_SUBSTR(t.ORG_PATH, '[^#]+', 1, 1) ORG_ID,REGEXP_SUBSTR(t.ORG_PATH, '[^#]+', 1, 2) PARENT_ID
,REGEXP_SUBSTR(t.ORG_PATH, '[^#]+', 1, 3) FULL_NAME,REGEXP_SUBSTR(t.ORG_PATH, '[^#]+', 1, 4) LVL
,REGEXP_SUBSTR(t.ORG_PATH, '[^#]+', 1, 5) ISLEAF FROM (
	SELECT DISTINCT regexp_substr(ORG_PATH, '[^|]+', 1, level) ORG_PATH FROM flt CONNECT BY LEVEL <= regexp_count(ORG_PATH, '|')+1 
) t 

SELECT REGEXP_SUBSTR(t.column_one, '[^ ]+', 1, 1) col_one,
       REGEXP_SUBSTR(t.column_one, '[^ ]+', 1, 2) col_two
 with temp as  (
       select 108 Name, 'test' Project, 'Err1, Err2, Err3' Error  from dual
       union all
       select 109, 'test2', 'Err1' from dual
 )

SELECT distinct Name, Project, trim(regexp_substr(str, '[^,]+', 1, level)) str
  FROM (SELECT Name, Project, Error str FROM temp) t
CONNECT BY instr(str, ',', 1, level - 1) > 0
order by Name

 */
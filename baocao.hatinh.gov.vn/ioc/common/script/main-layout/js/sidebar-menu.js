function VMenuMgr(_menuId) {
	var that=this;
	this.menuId=_menuId;
	this.buildMenu=buildMenu;
	this.loadMenu=function(_url,_opt,_options,_extra) {
		if (typeof _url === 'string' || _url instanceof String) {
			$.getJSON(_url, function(jsonData) {
				console.log('getJSON._url='+_url);
				var json=jsonData;
				if(_opt) {
					json=[{
						"id":"1","icon":"icon-user","text":"","hlink":"#","options":"0",
						"children":jsonData
					}];
				}
				
			    var _html=buildMenu(json,1,_options);	
			    console.log('_html='+_html.length); 
			    _html=_html+_extra;
			    waitUntil(function(){
			        return $('#sidebar-menu').length > 0;
			    }, function(){
			    	$('#sidebar-menu').html(_html);
			    	console.log('#sidebar-menu=loaded');
			    	//init_sidebar();
			    }, function(){
			        console.log("#sidebar-menu not exit");
			    },10,1000);
			});
		}
		else {
			var _html=buildMenu(_url,1,_options);
			_html=_html+_extra;
		    console.log('_html='+_html.length); 
		    waitUntil(function(){
		        return $('#sidebar-menu').length > 0;
		    }, function(){
		    	$('#sidebar-menu').html(_html);
		    	console.log('#sidebar-menu=loaded');
		    	//init_sidebar();
		    }, function(){
		        console.log("#sidebar-menu not exit");
		    },10,1000);
		}
	}	
	function waitUntil(isready, success, error, count, interval){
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
	    setTimeout(function(){
	        if (!count) {
	            // We have run out of retries
	            if (error !== undefined) {
	                error();
	            }
	        } else {
	            // Try again
	            waitUntil(isready, success, error, count -1, interval);
	        }
	    }, interval);
	}
	
	
	function buildMenu(menu_ar,menuType,options) {
		var _html='';
		var _icon,_text,_hlink;
		_icon = "icon";
		_text = "text";
		_hlink = "hlink";
		if(options!=undefined) {
			_icon = options.icon || "icon";
			_text = options.text || "text";
			_hlink = options.hlink || "hlink";
		}
		
		/*
		<li class="header">TRANG CHỦ</li>
		<li class="active treeview menu-open">
          <i class="fa fa-dashboard"></i> <span>Dashboard</span><span class="pull-right-container"><i class="fa fa-angle-left pull-right"></i></span>
          <ul class="treeview-menu">
            <li><a href="index.html"><i class="fa fa-circle-o"></i> Dashboard v1</a></li>
            <li class="active"><a href="index2.html"><i class="fa fa-circle-o"></i> Dashboard v2</a></li>
          </ul>
        </li>
		*/
		for(var i1=0;i1<menu_ar.length;i1++) {
			var item=menu_ar[i1];
			if(menuType==1) {
				if(item[_text])
					_html='<li class="header">'+item[_text]+'</li>';//TRANG CHỦ
				_html+=buildMenu(item.children,menuType+1,options);
			}
			else if(menuType==2) {
				var _active = "";
				var _pull = "";
				// if(item["active"]=="1"){
				// 	_active = " active";
				// }
				// console.log("_hlink:"+_hlink);
				
				// if(_hlink==activeLink){
				// 	_active = " active";
				// }
				let itemActive = checkActiveParent(item);
				if(itemActive){
					_active = " active";
				}
				_html += '<li id="'+item.id+'" class="treeview'+_active+'">';
				_html += '<a href="#"><i class="'+item[_icon]+'"></i> <span>'+item[_text]+'</span><span class="pull-right-container"><i class="fa fa-angle-left pull-right"></i></span></a>';
				if(item.children!=undefined && item.children.length>0) {
					_html += '<ul class="treeview-menu">';
					_html+=buildMenu(item.children,menuType+1,options);
					_html += '</ul>';
				}
				_html += ' </li>';
			}
			else {
				var _target="";
				if(item.options=='1') {
					_target=' target="_blank"';
				}
				let isActiveChild = checkActiveChild(item);
				if(isActiveChild){
					_html += '<li class="active" id="'+item.id+'"><a href="'+item[_hlink]+'" '+_target+'><i class="'+item[_icon]+'"></i>'+item[_text]+'</a>';
				}else{
					_html += '<li id="'+item.id+'"><a href="'+item[_hlink]+'" '+_target+'><i class="'+item[_icon]+'"></i>'+item[_text]+'</a>';
				}
				
                if(item.children!=undefined && item.children.length>0) {
                	_html += '<ul class="treeview-menu">';
                	_html+=buildMenu(item.children,menuType+1);
                	_html += ' </ul>';
                }
				_html += ' </li>';
			}
		}
		return _html;
	}

	function checkActiveParent(menuGroup) {
		let returnValue = null;
		let currentURLRaw = window.location.href;
		let _hostname = window.location.hostname;
		let _port = window.location.port;
		let prefixUrl = "http://"+_hostname+":"+_port;
		let listChildren = menuGroup.children;
		for (let index = 0; index < listChildren.length; index++) {
			const menuItem = listChildren[index];
			let fullItemUrl = prefixUrl + menuItem.hlink;
			if(fullItemUrl == currentURLRaw){
				returnValue = menuItem;
			}
		}
		return returnValue;
	}

	function checkActiveChild(menuChild) {
		let returnValue = false;
		let currentURLRaw = window.location.href;
		let _hostname = window.location.hostname;
		let _port = window.location.port;
		let prefixUrl = "http://"+_hostname+":"+_port;
		let fullItemUrl = prefixUrl+menuChild.hlink;
		if(fullItemUrl == currentURLRaw){
			returnValue =  true;
		}
		return returnValue;
	}
}

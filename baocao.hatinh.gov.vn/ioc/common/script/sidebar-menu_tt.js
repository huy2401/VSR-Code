function VMenuMgr(_url,tenant_id,user_group_id) {
	var _tenant_id=tenant_id;
	var _user_group_id=user_group_id;
	var that = this;
	var sqlMenu="MENU001";
	//var doClick=doClick;
	//this.change = change;
	//this.menuId = _menuId;
	//this.buildMenu = buildMenu;
	//var sqlTar = "SQL:select b.* from adm_usergroup_tar a, adm_target b where a.tar_id=b.tar_id and a.user_group_id=[I]";
	//var sqlTar="SQL:select b.* from adm_usergroup_tar a , adm_target b where b.tar_type=2 and a.tar_id=b.tar_id and a.user_group_id=[I]";
	var sqlTar = "TAR001";
	var sqlTar1 = "TAR002";
	var sqlTar2 = "TAR003";
	var sqlInfo = "TAR004";
	var sqlHead = "TAR005";
	var tmpddMenu = '<div class="top form-group" id="menu_search"> <div class="row"> <div class="col-sm-9 col-xs-12"> <div class="input-icon-right"> <span class="fa icon fa-search"></span> <input type="text" placeholder="Tìm kiếm" class="form-control"> </div> </div> <div class="col-sm-3 col-xs-12"> <div class="class="select-custom inline""> <select id="cboSearch" class="form-control" ><option value="2020">2020</option><option value="2019">2019</option><option value="2018">2018</option></select> </div> </div> </div> </div> <div class="content"> <div class="wrap"> <div class="logo"> <div class="img"> <!-- <img src="../theme/thutuong/uploads/byt.png" id="imgLogo"> --> <img src="" id="imgLogo"> </div> <!-- <div class="text-logo">Bộ Y tếsdadasdasd</div> --> <div class="text-logo" style="color:#FF8C00" id="divHeader"></div> </div> <div class="content-box" id="divTarget"> </div> </div> </div>';
	var tmpddMenu1 = '<div class="top form-group"> <div class="row"> <div class="col-sm-3 col-xs-12"> <div class="input-icon-right">  </div> </div> <div class="col-sm-6 col-xs-12"> <div class="input-icon-right">  </div> </div> </div> </div> <div class="content"> <div class="wrap"> <div class="logo"> <div class="img"> <!-- <img src="../theme/thutuong/uploads/byt.png" id="imgLogo"> --> <img src="" id="imgLogo"> </div> <!-- <div class="text-logo">Bộ Y tếsdadasdasd</div> --> <div class="text-logo" style="color:#FF8C00" id="divHeader"></div> </div> <div class="content-box" id="divTarget"> </div> </div> </div>';
	var json;
	this.loadMenu = function () {
		//hiếu update kiểm tra xem localStorage có dữ liệu menu chưa, chưa có thì query set vào localStorage, có rồi thì lấy localStorage ra
		if(localStorage.getItem("menu") && localStorage.getItem("menu") != '') {
			json = JSON.parse(localStorage.getItem("menu"));
		}
		else {
			var _sql_par=RSUtil.buildParam("", [_tenant_id,_user_group_id]);
			localStorage.setItem("menu", JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(sqlMenu, _sql_par))[0].JS_MENU);
			json = JSON.parse(JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(sqlMenu, _sql_par))[0].JS_MENU);
		}


		if(json){
			//console.log('json=' + JSON.stringify(json));
			_loadMenu(json);
		}
		else{
			$.getJSON(_url, function (jsonData) {
				json = jsonData;
				_loadMenu(json);
			});
		}
	}
	function _loadMenu(js){
		var _html = buildMenu(js);
		//console.log('_html=' + _html);
		$('#sidebar').html(_html);
		$("ul.sidebar-menus li").click(function () {
			$(this).parent().find('li.active').removeClass('active');
			$(this).addClass("active");
			var id=$(this).attr("id");

		});
		$('[data-toggle="tooltip"]').tooltip({
         	trigger : 'hover'
        });
        getActiveMenu();
	}

	function buildMenu(menu_ar) {
		var _html = '<ul class="sidebar-menus menus">';


		/*
		<ul class="menus">
		  <li class="active">
				<a href="#" style="background: #C62539;">
					<span class="icon"><img src="{ROOT}/theme/thutuong/img/icons/warning.svg"></span>
				</a>
			</li>
		</ul>
		*/
		if(tenant_id==10 && user_group_id==150){
			_html += '<li class="active">';
			_html += '	<a href="../main/manager.jsp?func=page/page/index" data-toggle="tooltip" data-original-title="TRANG CHỦ" data-placement="right">';
			_html += '		<div class="icon">';
			_html += '			<span class="-ap icon-menu"></span>';
			_html += '		</div>';
			_html += '	</a>';
			_html += '</li>';
		}
		for (var i1 = 0; i1 < menu_ar.length; i1++) {
			var item = menu_ar[i1];
			var _active = "";
			if (i1 == 0) {
				_active = " active";
			}
			_html += '<li id="' + item.id + '" class="' + _active + '">';
			if (item.options == "1") {
				if(item.icon){
					_html += '<a href="' + item.hlink + '" style="' + item.style + '" data-toggle="tooltip" title="'+ FormUtil.escape(item.text) +'" data-placement="right"><i class="' + item.icon + '"></i> </a>';
				}
				else{
					if(tenant_id==10 && user_group_id==150){
						_html += '<a href="' + item.hlink  + '" data-toggle="tooltip" title="'+ FormUtil.escape(item.text) +'" data-placement="right"><span class="icon ' + item.img + '"></span> </a>';
					}
					else{
						_html += '<a href="' + item.hlink + '" style="' + item.style + '" data-toggle="tooltip" title="'+ FormUtil.escape(item.text) +'" data-placement="right"><span class="icon"><img src="' + item.img + '"></span> </a>';
					}
				}

			}
			else{
				var oneChildMenu = getOneChildMenu(item.id);
				if(item.icon){
					if(oneChildMenu){
						_html += '<a  href="' + oneChildMenu.hlink + '" style="' + item.style + '" data-toggle="tooltip" title="'+ FormUtil.escape(item.text) +'" data-placement="right"><i class="' + item.icon + '"></i> </a>';
					}
					else{
						_html += '<a  onclick="menuObject.buildMenuChildren(' + item.id + ')" style="' + item.style + '" data-toggle="tooltip" title="'+ FormUtil.escape(item.text) +'" data-placement="right"><i class="' + item.icon + '"></i> </a>';
					}
				}
				else{
					if(oneChildMenu){
						_html += '<a  href="' + item.hlink + '" data-toggle="tooltip" title="'+ FormUtil.escape(item.text) +'" data-placement="right"><span class="icon"><img src="' + item.img + '"></span> </a>';
					}
					else{
						_html += '<a  onclick="menuObject.buildMenuChildren(' + item.id + ')" data-toggle="tooltip" title="'+ FormUtil.escape(item.text) +'" data-placement="right"><span class="icon"><img src="' + item.img + '"></span> </a>';
					}
				}
			}
				

			_html += ' </li>';
		}
		_html = _html + '</ul>';
		//buildMenuChildren(menu_ar[0].id);
		getActiveMenu();
		$('[data-toggle="tooltip"]').tooltip({
          trigger : 'hover'
        });

		return _html;

	}
	function getOneChildMenu(parent_id){
		if(!json){
			$.getJSON(_url, function (jsonData) {
				json = jsonData;
			});
		}
		for (var i = 0; i < json.length; i++) {
			if (json[i].id == parent_id) {
				var items = json[i].children;
			     //console.log(items.length);
				if (items.length==1)return items[0] ;
			}
		} 
		return null ;
	}
	
	this.buildMenuChildren = function (parent_id) {
		var _html = '';
		if(json){
			_buildMenuChildren(parent_id);
		}
		else{
			$.getJSON(_url, function (jsonData) {
				json = jsonData;
				_buildMenuChildren(parent_id)
			});
		}
		//return _html;
	}
	function _buildMenuChildren(parent_id){
		for (var i = 0; i < json.length; i++) {

			/*
			<div class="sidebar-extend">
			<div class="title">Nghiệp vụ</div>
			<div class="nav-extend fa"></div>
		    
			<ul class="menus">
			<li >
				<a >
					<span class="icon" style="background-image: url({ROOT}/theme/thutuong/img/icons/white/muctieuquochoi.svg);">
						<img src="{ROOT}/theme/thutuong/img/icons/muctieuquochoi.svg">
					</span>
					<span class="ttext">Mục tiêu của Quốc Hội</span>
				</a>
				
			</li>
		   
			</ul>
			</div>
			*/
			//console.log(json[i]);
			if (json[i].id == parent_id) {					
				_html = '<div class="title"  data-id="'+parent_id+'">' + FormUtil.escape(json[i].text) + '</div><div class="nav-extend fa"></div>' +
					'<div id="scrollbarmenus" style="position: absolute;top: 60px;bottom: 0px;right: 10px;left: 10px;overflow:auto">';
				if(json[i].options == '3'){
					_html += '<ul class="menus list-menus-ht">';
				} else {
					_html += '<ul class="menus">';
				}						
											
				//console.log(json[i].text);
				$('#sidebar-extend-title').text(FormUtil.escape(json[i].text));
				items = json[i].children;
				for (var i1 = 0; i1 < items.length; i1++) {
					item = items[i1];
					if (item != null) {
						var _active = "";
						if (i1 == 0) {
							_active = " active";
						}
						/* 	_html += '<li id="' + item.id + '" class="' + _active + '">';
							_html += '<a href="' + item.hlink + '"><i class="' + item.icon + '"></i> <span>' + item.text + '</span><span class="pull-right-container"><i class="fa fa-angle-left pull-right"></i></span></a>';
							_html += ' </li>';
							 */
						_html += '<li >';
						if (item.options != 1) {
							_html += '<a  href="' + item.hlink + '" data-option="' + item.options + '" >';
							//tmpddMenu="";
						} else {
							_html += '<a >';
							//tmpddMenu = '<div class="top form-group"> <div class="row"> <div class="col-sm-3 col-xs-12"> <div class="input-icon-right"> <span class="fa icon fa-search"></span> <input type="text" placeholder="Tìm kiếm" class="form-control"> </div> </div> <div class="col-sm-6 col-xs-12"> <div class="input-icon-right"> <span class="icon -ap icon-calendar22"></span> <input type="text" placeholder="Tìm kiếm" class="form-control"> </div> </div> </div> </div> <div class="content"> <div class="wrap"> <div class="logo"> <div class="img"> <!-- <img src="../theme/thutuong/uploads/byt.png" id="imgLogo"> --> <img src="" id="imgLogo"> </div> <!-- <div class="text-logo">Bộ Y tếsdadasdasd</div> --> <div class="text-logo" id="divHeader"></div> </div> <div class="content-box" id="divTarget"> </div> </div> </div>';
							//console.log("xxxxx:"+tmpddMenu);
						}
						
						if(item.img){
							_html += '<span class="icon">';
							_html += '<img src="' + item.img + '">';
							_html += '</span>';
						}
						else{
							_html += '<i class="' + item.icon + '"></i>';
						}
						_html += '<span class="text">' + FormUtil.escape(item.text) + '</span>';
						_html += '</a>';
						//nếu option = 3 và có con thì render các menu con lên
						if(json[i].options == '3' && item.children !=undefined && item.children.length > 0 && item.options == '3'){
							_html += renderMenuChild(item.children);
						}
						_html += '</li>';							
					}
				}
				

			}

		}
		_html = _html + '</ul></div><div class="box-child-content"><div id="box-child-content"></div></div>';
		//console.log('_html=' + _html);
		$('.sidebar-extend').html(_html);
		$("#scrollbarmenus").getNiceScroll().remove();

		if($("#scrollbarmenus").length){
			$("#scrollbarmenus").niceScroll({
	        	cursorwidth:"6px",
		        cursorborderradius:0,
		        cursorcolor:"rgba(0,0,0,0.1)",
		    });
		}
		$("body").removeClass("expand-sidebar");
		$(this).removeClass("active");
		$(".nav-extend").click(function () {
			if ($(this).hasClass("active")) {
				$("body").removeClass("expand-sidebar");
				$(this).removeClass("active");

			} else {
				$("body").addClass("expand-sidebar");
				$(this).addClass("active");
			}
		});
		$(".list-menus-ht a").click(function(e){
			var parent=$(this).parent();
			if(parent.find(">ul").length){
				e.preventDefault();
				if(parent.hasClass("open")){
					parent.find(">ul").css({"display":"none"});
					parent.removeClass("open");
					
				}else{
					parent.find(">ul").css({"display":"block"});
					parent.addClass("open");
					
				}
				
				parent.siblings().find(">ul").css({"display":"none"});
				parent.siblings().removeClass("open");
			}
		});
		$(".overlay").click(function () {
			$(this).removeClass("show");
			//console.log("show");
			$(".box-child-content").removeClass("opened");

		});
		$(".sidebar-extend .menus a").click(function () {
			//console.log('abc'+$(this).data('option'));
			if (parseInt($(this).data('option')) != 0) {
				var _opt=parseInt($(this).data('option'));
				if(_opt==4 || _opt==2 || _opt==5){
					$(".box-child-content").html(tmpddMenu);
					if (_opt == 2 || _opt==5) {
						$("#menu_search").hide();
					} else {
						$("#menu_search").show();
					} 
					$(".box-child-content").toggleClass("opened");
					$(this).parent().toggleClass("active");
					$(this).parent().siblings().removeClass("active");
					$(".overlay").addClass("show");
					$("#cboSearch").change(function () {
						var src = $("#cboSearch").val();
						if (src == "2020" || src == "2019" || src == "2018") {
							initControl(4,0);
						}
					});
					if(parseInt($(this).attr('parent_id')))
						initControl(_opt,parseInt($(this).attr('parent_id')));
					else 
						initControl(_opt,0);
				}
			}

		});
		$(".overlay").click(function () {
			$(this).removeClass("show");
			//console.log("show");

		});
		
		
		getChildActiveMenu();
		
		localStorage.setItem("parent_id", parent_id);
	}
	function renderMenuChild(menuTmp){
		var strHtml = '<ul>';
		for(var i=0; i< menuTmp.length; i++){
			var itemTmp = menuTmp[i];
			strHtml += '<li><a href="'+ (itemTmp.hlink != '' ? itemTmp.hlink : "#") +'" data-option="' + itemTmp.options + '"'
			if(itemTmp.parent_id){
				strHtml += ' parent_id="' +itemTmp.parent_id+ '"';
			}
			strHtml +='>'+ FormUtil.escape(itemTmp.text) +'</a></li>';
			if(itemTmp.children !=undefined && itemTmp.children.length > 0){
				strHtml += renderMenuChild(itemTmp.children);
			}
		}
		strHtml += '</ul>';
		return strHtml;
	}

//	function doLoad() {
//		//$.i18n().locale = (typeof lang !== 'undefined') ? lang : 'vn';
//		initControl();
//		//bindEvent();
//	}
	//	function initControl() {
	//		var _sql_par = RSUtil.buildParam("", [user_group_id]);
	//		var _json = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(sqlHead, _sql_par));
	//		var _item = _json[0];
	//		$("#divHeader").html(_item.TAR_TITLE);
	//		$("#imgLogo").attr("src", _item.TAR_ICON);
	//		_json = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(sqlTar, _sql_par));
	//		var _html = '';
	//		for (var i = 0; i < _json.length; i++) {
	//			var _item = _json[i];
	//
	//			_html += '<div class="item">';
	//			_html += '<div class="number">';
	//			_html += '<span class="txt">MỤC TIÊU</span>';
	//			_html += '<div id="divCODE">' + _item.TAR_CODE + '</div>';
	//			_html += '</div>';
	//			_html += '<div class="text-content"><a onclick="ddMenu.click(' + _item.TAR_ID + ')">' + _item.TAR_TITLE + '</a></div>';
	//			_html += '</div>';
	//		}
	//		console.log(_html);
	//		$('#divTarget').html(_html);
	//	}
	function initControl(option,parent_id) {
		//option=2;
		if(option=="2"){
			var _sql_par = RSUtil.buildParam("", [user_group_id]);
			var _json = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(sqlHead, _sql_par));
			var _item = _json[0];
			//$("#divHeader").html(_item.TAR_TITLE);
			$("#divHeader").html("Tình hình kết nối liên thông");
			$("#imgLogo").attr("src", "../theme/thutuong/img/ktxh/Lien_thong_nho.svg");
			//_sql_par = RSUtil.buildParam("", [src]);
			_json = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(sqlTar1, []));
			var _html = '';
			_html += '<table class="table-ct">';
			_html += '<thead class="title-box">';
			_html += '<th>STT</th>';
			_html += '<th class="tleft">BỘ, CƠ QUAN, ĐỊA PHƯƠNG</th>';
			_html += '<th  class="tleft">CHẾ ĐỘ BÁO CÁO</th>';
			//_html+='<th  class="tright">THỰC HIỆN</th>';
			_html += '</thead>';
			_html += '<tbody>';
			for (var i = 0; i < _json.length; i++) {
				var _item = _json[i];
				var _content = JSON.parse(_item.TAR_CONTENT);
				_html += '<tr>';
				_html += '<div class="item">';
				_html += '<div class="number">';
				if (_item.TAR_CODE) {
					_html += '<td class="number">' + _item.TAR_CODE + '</td>';
				}
				else {
					_html += '<td class="number"></td>';
				}
				_html += '<td class="text-content">' + _item.TAR_TITLE + '</td>';
				_html += '<td  class="tleft f12 nowrap"><a onclick="menuObject.doClick(' + _item.TAR_ID + ')">' + _content.TITLE_1 + '</a></td>';
				//_html += '<td class="tright f12">' + _content.TITLE_2 + '</td>';
				//_html+='<td class="tright f12">'+_content.TITLE_3+'</td>';
				_html += '</tr>';
			}
			_html += '</tbody>';
			_html += '</table>';
		}
		else if(option=="5"){
			var _sql_par = RSUtil.buildParam("", [user_group_id]);
			var _json = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(sqlHead, _sql_par));
			var _item = _json[0];
			//$("#divHeader").html(_item.TAR_TITLE);
			$("#divHeader").html("Tình hình kết nối liên thông");
			$("#imgLogo").attr("src", "../theme/thutuong/img/ktxh/Lien_thong_nho.svg");
			_sql_par = RSUtil.buildParam("", [parent_id]);
			_json = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(sqlTar2, _sql_par));
			var _html = '';
			_html += '<table class="table-ct">';
			_html += '<thead class="title-box">';
			_html += '<th>STT</th>';
			_html += '<th class="tleft">BỘ, CƠ QUAN, ĐỊA PHƯƠNG</th>';
			_html += '<th  class="tleft">CHẾ ĐỘ BÁO CÁO</th>';
			//_html+='<th  class="tright">THỰC HIỆN</th>';
			_html += '</thead>';
			_html += '<tbody>';
			for (var i = 0; i < _json.length; i++) {
				var _item = _json[i];
				var _content = JSON.parse(_item.TAR_CONTENT);
				_html += '<tr>';
				_html += '<div class="item">';
				_html += '<div class="number">';
				if (_item.TAR_CODE) {
					_html += '<td class="number">' + _item.TAR_CODE + '</td>';
				}
				else {
					_html += '<td class="number"></td>';
				}
				_html += '<td class="text-content">' + _item.TAR_TITLE + '</td>';
				_html += '<td  class="tleft f12 nowrap"><a onclick="menuObject.doClick(' + _item.TAR_ID + ')">' + _content.TITLE_1 + '</a></td>';
				//_html += '<td class="tright f12">' + _content.TITLE_2 + '</td>';
				//_html+='<td class="tright f12">'+_content.TITLE_3+'</td>';
				_html += '</tr>';
			}
			_html += '</tbody>';
			_html += '</table>';
		}
		else if (option=="4"){
			var src = $("#cboSearch").val();
			var _sql_par = RSUtil.buildParam("", [user_group_id]);
			var _json = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(sqlHead, _sql_par));
			var _item = _json[0];
			$("#divHeader").html(_item.TAR_TITLE);
			$("#imgLogo").attr("src", _item.TAR_ICON);
			_sql_par = RSUtil.buildParam("", [src]);
			_json = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(sqlTar, _sql_par));
			var _html = '';
			_html += '<table class="table-ct">';
			_html += '<thead class="title-box">';
			_html += '<th colspan="2">TÊN CHỈ TIÊU</th>';
			_html += '<th class="tright">QUỐC HỘI</th>';
			_html += '<th  class="tright">CHÍNH PHỦ</th>';
			//_html+='<th  class="tright">THỰC HIỆN</th>';
			_html += '</thead>';
			_html += '<tbody>';
			for (var i = 0; i < _json.length; i++) {
				var _item = _json[i];
				var _content = JSON.parse(_item.TAR_CONTENT);
				_html += '<tr>';
				_html += '<div class="item">';
				_html += '<div class="number">';
				if (_item.TAR_CODE) {
					_html += '<td class="number">CHỈ TIÊU ' + _item.TAR_CODE + '</td>';
				}
				else {
					_html += '<td class="number"></td>';
				}
				_html += '<td class="text-content"><a onclick="menuObject.doClick(' + _item.TAR_ID + ')">' + _item.TAR_TITLE + '</a></td>';
				_html += '<td  class="tright f12 nowrap">' + _content.TITLE_1 + '</td>';
				_html += '<td class="tright f12">' + _content.TITLE_2 + '</td>';
				//_html+='<td class="tright f12">'+_content.TITLE_3+'</td>';
				_html += '</tr>';
			}
			_html += '</tbody>';
			_html += '</table>';
		}
		//console.log(_html);
		$('#divTarget').html(_html);
	}
	this.doClick = function(id) {
		var _sql_par = RSUtil.buildParam("", [id]);
		var _json = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(sqlInfo, _sql_par));
		var _link = _json[0].LINK;
//		localStorage.removeItem("parent_id");
//        localStorage.setItem("parent_id", parent_id);
		window.location = ctx+"/main/manager.jsp?func=page/dashboard/DAS007&vid=2&code=" + _link;
	}
	function getChildActiveMenu(){
		var pathname=window.location.pathname;
        var search=window.location.search
        var url =pathname + search;
        
        $(".sidebar-extend li").each(function(i){
            var href=$(this).find(">a").attr("href");
            var parent_id="";
            if(url == href){
            	 $(this).siblings().removeClass("active");
                $(this).addClass("active");
                $(this).parents("li").addClass("open").removeClass("active");
                parent_id= $(this).parents(".sidebar-extend").find(">.title").attr("data-id");
               	localStorage.removeItem("parent_id");
                localStorage.setItem("parent_id", parent_id);
              
            }else{
            	localStorage.removeItem("parent_id");
            }
        });
	}
	function getActiveMenu(){
		$("#sidebar li").each(function(){
            
            var id=$(this).attr("id");
            var parent_id=localStorage.getItem("parent_id");
            if(parent_id == id){
             	$(this).addClass("active");
            }else{
            	$(this).removeClass("active");
            }
        });
	}
}

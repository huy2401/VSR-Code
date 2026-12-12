

//--------------------------------------------------------------------------------------------------------
var Tree={	
		
	init:function (ctlId,menu_ar, menuType, clickFunc, icon, icon1, callback, callback1, selAll) {
		var _html = '';
		if (menuType == 1) {
			_html += '<ul class="tree-list-cus">';
		}else if (menuType == 2) {
			_html += '<ul class="tree-list-cus no-icon">';
		}
		for (var i1 = 0; i1 < menu_ar.length; i1++) {
			var item = menu_ar[i1];
			if (menuType == 1) {
				/*
				<a href="#">
							<span class="down -ap icon-chevron-thin-down"></span>Văn phòng chính phủ
							<span class="icon nc-icon-outline business_bank"></span>

						</a>
						<div class="options dropdown">
							<span data-toggle="dropdown" class="icon -ap  icon-dots-three-horizontal"></span>
							<ul class="dropdown-menu">
								<li><a href="#"><span class="li-icon -ap icon-plus3"></span> Thêm mới</a></li>
								<li><a href="#"><span class="li-icon fa fa-trash-o"></span> Xoá</a></li>
							</ul>
						</div>
				*/
				if(i1==0)
					_html += '<li class="opened">';
				else
					_html += '<li>';
				_html += '<a onclick="'+clickFunc+'('+(item.ID != undefined?item.ID:item.id)+')">';
				_html += '<span class="down -ap icon-chevron-thin-down"></span>';
				// _html +=  (item.TEXT!= undefined?item.TEXT:FormUtil.unescape(item.text));
				_html +=  (item.TEXT!= undefined?item.TEXT:FormUtil.escape(item.text));
				_html += '<span class="icon nc-icon-outline '+icon+'"></span>';
				_html += '</a>';
				
				if (item.children != undefined && item.children.length > 0) {
					_html += this.buildDropDown(callback,item);
					_html += this.buildChild(item.children, menuType,clickFunc,icon1,callback, callback1,selAll);
				}
				else{
					_html += this.buildDropDown(callback1,item);
				}
				_html += '</li>';
				//_html += '</ul>';
			} else if (menuType == 2) {//tree with checkbox
				//_html += '<ul class="tree-list-cus no-icon">';
				if (item.children != undefined && item.children.length > 0) {
					_html += '<li class="no-icon">';
					_html += '<div class="item">';
					_html += '<span class="down -ap icon-chevron-thin-down"></span>';
					_html += '<div class="check-action">';
					_html += '<input type="checkbox" class="check" id="'+(item.ID != undefined?item.ID:item.id)+'" onclick="'+clickFunc+'('+item.id+')" ';
					if(selAll)
						_html+='checked';
					_html+='>';
					_html += '<span class="name">'+(item.TEXT!= undefined?item.TEXT:item.text)+'</span>';
					_html += '</div>';
					_html += '</div>';
					_html += this.buildChild(item.children, menuType,clickFunc,icon1,callback, callback1,selAll);
					_html += '</li>';
				}
				else{
					_html += '<li class="no-child">';
					_html += '<div class="item">';
					_html += '<div class="check-action">';
					_html += '<input type="checkbox" class="check" id="'+(item.ID != undefined?item.ID:item.id)+'" onclick="'+clickFunc+'('+item.id+')" ';
					if(selAll)
						_html+='checked';
					_html+='>';
					_html += '<span class="name">'+(item.TEXT!= undefined?item.TEXT:item.text)+'</span>';
					_html += '</div>';
					_html += '</div>';	
					_html += '</li>';
				}
				//_html += '</ul>';

			} else {
				var _target = "";
				if (item.options == '1') {
					_target = ' target="_blank"';
				}
				_html += '<li id="' + item.id + '"><a href="' + item.hlink
						+ '" ' + _target + '>' + item.text + '</a>';
				if (item.children != undefined && item.children.length > 0) {
					_html += '<ul class="menu-child">';
					_html += buildTree(item.children, menuType + 1);
					_html += '</ul>';
				}
				_html += '</li>';
			}
		}
		_html += '</ul>';
		$('#'+ctlId).html(_html);  
		
		// $(".tree-list-cus").on("click","a",function(e){
		// 	$parent = $(this).parent();
		// 	$parents = $parent.parents("li");
        
	 //        if ($parent.find(">ul").length) {
	            
	           
	 //            $parent.siblings().removeClass("opened active");
	            
	 //            if($parent.hasClass("opened")){
	 //            	$parent.removeClass("opened");
	 //            	$parent.find("li").removeClass("active opened");
	 //            }else{
	 //            	$parent.addClass("opened");
	 //            	$(".do-nicescroll").getNiceScroll().resize();
	 //            }
	            

	 //        } else {

	 //            $(".do-nicescroll").getNiceScroll().resize();
	 //            $parent.siblings().removeClass("opened active");
	 //            $parents.siblings().removeClass("opened active");
	 //            $parents.siblings().find("li").removeClass("opened active");
	 //            $parent.siblings().find("li").removeClass("opened active");
	 //            $parent.addClass("active");
	 //            $parents.removeClass("active");
	 //        }
		// });
		$(".tree-list-cus").on("click","a",function(e){
			$parent = $(this).parent();
			$parents = $parent.parents("li");
        	$parent.siblings().removeClass("active");
        	$parent.addClass("active");
		});
		$(".tree-list-cus .down").unbind().click(function(e){
			$parent=$(this).parent().parent();
			
			$parents = $parent.parents("li");
			console.log("------------demo");
        
	        if ($parent.find(">ul").length) {
	            
	            $(".do-nicescroll").getNiceScroll().resize();
	            $parent.siblings().removeClass("opened");
	            
	            if($parent.hasClass("opened")){
	            	$parent.removeClass("opened");
	            	console.log("demo");
	            }else{
	            	$parent.addClass("opened");
	            	console.log("------------demo1");
	            	
	            }
	            

	        } 
			
		})
	},
	buildChild:function(menu_ar, menuType, clickFunc,icon, callback, callback1,selAll){
		var _html = '';
		_html += '<ul class="menu-child">';
		for (var i1 = 0; i1 < menu_ar.length; i1++) {
			var item = menu_ar[i1];
			if(menuType==1){
				
				_html += '<li>';
				_html += '<a onclick="'+clickFunc+'('+item.id+')">';
				_html += '<span class="down -ap icon-chevron-thin-down"></span>';
				_html += FormUtil.unescape(item.text)
				_html += '<span class="icon nc-icon-outline '+icon+'"></span>';
				_html += '</a>';
				
				if (item.children != undefined && item.children.length > 0) {
					_html += this.buildDropDown(callback,item);
					_html += this.buildChild(item.children, menuType,clickFunc,icon,callback, callback1,selAll);
				}
				else{
					_html += this.buildDropDown(callback1,item);
				}
				//_html += this.buildDropDown(callback,item);
				_html += '</li>';
			}
			else if(menuType==2){
				/*
				<div class="item">
				        			<span class="down -ap icon-chevron-thin-down"></span>
						        	<div class="check-action">
						        		<input type="checkbox" class="check">
						        		<span class="name">TT021 Số TTHC</span>
						        	</div>
								</div>
								*/
				_html += '<li>';
				_html += '<div class="item">';
				if (item.children != undefined && item.children.length > 0) {
					_html += '<span class="down -ap icon-chevron-thin-down"></span>';
				}
				_html += '<div class="check-action">';
				_html += '<input type="checkbox" class="check" id="'+(item.ID != undefined?item.ID:item.id)+'" onclick="'+clickFunc+'('+item.id+')" ';
				if(selAll)
					_html+='checked';
				_html+='>';
				_html += '<span class="name">'+item.text+'</span>';
				_html += '</div>';
				_html += '</div>';	
				if (item.children != undefined && item.children.length > 0) {
					_html += this.buildChild(item.children, menuType,clickFunc,icon,callback, callback1,selAll);
				}
				_html += '</li>';
			}
		}
		_html += '</ul>';
		return _html;
	},
	buildDropDown:function(callback,item){
		if(callback && callback.length>0){
			var _html = '';
			_html += '<div class="options dropdown">'
			_html += '<span class="icon -ap  icon-dots-three-vertical" data-toggle="dropdown"></span>';
			_html += '<ul class="dropdown-menu">';
			for(var j=0; j<callback.length;j++){
				var _ctx = callback[j];
				_html += '<li><a href="#" onclick="'+_ctx.func+'('+(item.ID != undefined?item.ID:item.id)+')">'
				_html += '<span class="-ap li-icon '+_ctx.icon+'"></span> '+_ctx.text+'</a></li>';
			}
	        _html += '</ul>';
	        _html += '</div>';
	        return _html;
		}
		return '';
	}
}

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

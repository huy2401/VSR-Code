class LoadingUtil {
    showLoading (_func, _ele, _timeout = 200) {
        NProgress.start();
        if(_ele) {
            $('#'+_ele).css('opacity','0.1');
        }
        try {
            setTimeout(function () {
                _func();
                NProgress.done();
                if(_ele) {
                    $('#'+_ele).css('opacity','1');
                }
            },_timeout);
        }
        catch (e) {
            console.log('loading err:'+e);
        }
    }
}
#import <UIKit/UIKit.h>
#import "UnityAppController.h"

extern "C" bool RiseOnDebugIsDark(void) {
    return UnityGetGLViewController().traitCollection.userInterfaceStyle == UIUserInterfaceStyleDark;
}
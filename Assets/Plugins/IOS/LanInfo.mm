#import <Foundation/Foundation.h>
#import <ifaddrs.h>
#import <arpa/inet.h>
#import <net/if.h>

extern "C" const char* IOS_GetLocalIPv4()
{
    static char out[INET_ADDRSTRLEN];
    out[0] = 0;

    struct ifaddrs *ifaddr = NULL;
    if (getifaddrs(&ifaddr) != 0 || !ifaddr) return out;

    for (struct ifaddrs *ifa = ifaddr; ifa; ifa = ifa->ifa_next)
    {
        if (!ifa->ifa_addr) continue;
        if (ifa->ifa_addr->sa_family != AF_INET) continue;
        if ((ifa->ifa_flags & IFF_LOOPBACK) != 0) continue;

        struct sockaddr_in *sa = (struct sockaddr_in*)ifa->ifa_addr;
        inet_ntop(AF_INET, &(sa->sin_addr), out, sizeof(out));
        if (out[0] != 0) break;
    }

    freeifaddrs(ifaddr);
    return out;
}

"""Pure layout model, no UI or filesystem operations."""
from itertools import product

def geometry(width, height, columns, rows, widths, dpi):
    cols = max(1, min(columns or 4, (width-32)//314))
    limit = min(rows or 3, 1+max(0,height-(530 if rows else 650))//260)
    unit = min(336, (width-32)//cols-14)
    px = lambda x: round(x*dpi)
    starts = [0]
    row = count = 1
    used = 0
    for i, span in enumerate(widths):
        span = min(cols,span)
        if used+span > cols:
            row += 1
            used = 0
            if row > limit:
                row = 1
                starts.append(i)
        used += span
        count = max(count,row)
    room = height - 260*(count-1)
    top = room - 310
    for links,compact in product((False,True),repeat=2):
        small = compact or room<780
        search = top-((122 if small else 176) if links else 80)
        if room<650:
            search=96+max(7,(search-96)//2)
        assert search>=96 and search+58<top
        if links:
            assert search+(106 if small else 160)<top
        if room>=650:
            assert search>=96+98+8
    seen=[]
    for first,end in zip(starts,starts[1:]+[len(widths)]):
        pos=first
        y=top
        while pos<end:
            last=pos
            units=0
            while last<end and units+min(cols,widths[last])<=cols:
                units+=min(cols,widths[last])
                last+=1
            assert last>pos
            x=width//2-((unit+14)*units-14)//2
            right=0
            while pos<last:
                size=(unit+14)*min(cols,widths[pos])-14
                assert px(x)>=right and px(size)>=px(300)
                right=px(x)+px(size)
                assert right<=px(width) and px(y)+px(246)<px(height-52)
                seen.append(pos)
                x+=size+14
                pos+=1
            y+=260
        assert y<=top+260*count
    assert seen==list(range(len(widths)))

def run():
    total=0
    for args in product([679,680,800,974,1024,1280,1366,1920],
                        [529,530,649,650,779,780,789,790,909,910,980,1049,1050,1080,1170,1440],
                        range(5), range(4),
                        [[1]*3,[2,2,1]*6+[2,1],[2]*20,[1,2]*10,[1]*20],
                        [1,1.25,1.5,2]):
        geometry(*args)
        total+=1
    print("Grid geometry OK:",total)

if __name__=="__main__":
    run()

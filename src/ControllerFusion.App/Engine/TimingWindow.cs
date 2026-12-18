using System.Diagnostics;

namespace ControllerFusion.Engine;

// One ring per timing boundary. Only copy under the producer lock, sort on the reader.
internal sealed class TimingWindow
{
    const int Capacity=2048;
    readonly double[] values=new double[Capacity],scratch=new double[Capacity];
    int count,next;
    long previous;
    public void Clear(){lock(values){previous=count=next=0;}}
    public void Input(long now)
    {
        lock(values)
        {
            if(previous>0 && now>=previous) Add(Stopwatch.GetElapsedTime(previous,now).TotalMilliseconds);
            previous=now;
        }
    }
    public void Record(double ms){lock(values) Add(ms);}
    void Add(double ms)
    {
        values[next]=ms;
        next=(next+1)%Capacity;
        if(count<Capacity)count++;
    }
    internal record Summary(int Count,double Min,double Mean,double Max,double P50,double P95,double P99,double Jitter,int LongGaps,int[] Distribution);
    public Summary? Read()
    {
        lock(scratch)
        {
            int n;
            lock(values){n=count;Array.Copy(values,scratch,n);}
            if(n==0)return null;
            Array.Sort(scratch,0,n);
            double P(double q)=>scratch[(int)Math.Ceiling(q*n)-1];
            double sum=0,variance=0,median=P(.5);
            int gaps=0;
            var bins=new int[6];
            for(int i=0;i<n;i++)
            {
                double x=scratch[i];sum+=x;
                if(median>0 && x>median*2)gaps++;
                bins[x switch { <=.1=>0, <=.25=>1, <=.5=>2, <=1=>3, <=2=>4,_=>5 }]++;
            }
            double mean=sum/n;
            for(int i=0;i<n;i++){double delta=scratch[i]-mean;variance+=delta*delta;}
            return new(n,scratch[0],mean,scratch[n-1],median,P(.95),P(.99),Math.Sqrt(variance/n),gaps,bins);
        }
    }
}
